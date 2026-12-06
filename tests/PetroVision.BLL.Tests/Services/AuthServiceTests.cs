using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using PetroVision.BLL.DTOs;
using PetroVision.BLL.Exceptions;
using PetroVision.BLL.Services;
using PetroVision.BLL.Settings;
using PetroVision.BLL.Tests.Fakes;
using PetroVision.BLL.Tests.Infrastructure;
using PetroVision.DAL.Entities;
using PetroVision.DAL.Enums;

namespace PetroVision.BLL.Tests.Services;

public sealed class AuthServiceTests : IDisposable
{
    private readonly TestDatabase _database = new();
    private readonly FakeTimeProvider _time = TestClock.Create();
    private readonly FakeEmailSender _email = new();

    public void Dispose() => _database.Dispose();

    private async Task<T> WithServiceAsync<T>(Func<AuthService, Task<T>> action)
    {
        await using var db = _database.CreateContext();
        var tokens = new TokenService(Options.Create(new JwtSettings { Key = new string('k', 48), ExpiryMinutes = 60 }), _time);
        var audit = new AuditLogger(db, FakeCurrentUser.Anonymous, _time);
        return await action(new AuthService(db, tokens, audit, _email, _time, NullLogger<AuthService>.Instance, new RecordingEventNotifier()));
    }

    private async Task<User> UserAsync(UserStatus status = UserStatus.Active, UserRole role = UserRole.Agent)
    {
        await using var db = _database.CreateContext();
        var department = await TestData.AddDepartmentAsync(db);
        return await TestData.AddUserAsync(db, role, department, status);
    }

    private Task<LoginResponseDto> LoginAsync(string identifier, string password)
        => WithServiceAsync(s => s.LoginAsync(new LoginRequestDto { Identifier = identifier, Password = password }));

    private Task<MessageResponseDto> ForgotAsync(User user)
        => WithServiceAsync(s => s.ForgotPasswordAsync(new ForgotPasswordDto { Identifier = user.Email }));

    private Task<MessageResponseDto> ResetAsync(User user, string code, string newPassword = "NewPassw0rd!")
        => WithServiceAsync(s => s.ResetPasswordAsync(new ResetPasswordDto
        {
            Identifier = user.Email, Code = code, NewPassword = newPassword
        }));

    private static string WrongCode(string code) => ((int.Parse(code) + 1) % 1_000_000).ToString("D6");

    // ---------- login ----------

    [Fact]
    public async Task Login_with_email_returns_a_token_and_records_activity()
    {
        var user = await UserAsync();

        var response = await LoginAsync(user.Email, TestData.Password);

        Assert.False(string.IsNullOrEmpty(response.Token));
        Assert.Equal(_time.UtcNow().AddMinutes(60), response.ExpiresAt);
        Assert.Equal(user.Id, response.User.Id);

        await using var db = _database.CreateContext();
        Assert.Equal(_time.UtcNow(), (await db.Users.SingleAsync(u => u.Id == user.Id)).LastActiveAt);
    }

    [Fact]
    public async Task Login_with_employee_code_works()
    {
        var user = await UserAsync();

        var response = await LoginAsync(user.EmployeeCode, TestData.Password);

        Assert.Equal(user.Id, response.User.Id);
    }

    [Fact]
    public async Task Wrong_password_and_unknown_user_give_the_same_error()
    {
        var user = await UserAsync();

        await Assert.ThrowsAsync<InvalidCredentialsException>(() => LoginAsync(user.Email, "wrong-password"));
        await Assert.ThrowsAsync<InvalidCredentialsException>(() => LoginAsync("nobody@petrovision.test", TestData.Password));
    }

    [Theory]
    [InlineData(UserStatus.Pending)]
    [InlineData(UserStatus.Rejected)]
    [InlineData(UserStatus.Expired)]
    public async Task Inactive_accounts_cannot_log_in(UserStatus status)
    {
        var user = await UserAsync(status);

        await Assert.ThrowsAsync<ForbiddenException>(() => LoginAsync(user.Email, TestData.Password));
    }

    // ---------- sign-up ----------

    [Fact]
    public async Task Owner_accounts_cannot_be_requested()
    {
        await using var db = _database.CreateContext();
        var department = await TestData.AddDepartmentAsync(db);

        await Assert.ThrowsAsync<BadRequestException>(() => WithServiceAsync(s => s.SignupAsync(new SignupRequestDto
        {
            FullName = "New Owner", EmployeeCode = "9001", Email = "owner2@petrovision.test",
            Password = TestData.Password, Role = UserRole.Owner, DepartmentId = department.Id
        })));
    }

    [Fact]
    public async Task Sign_up_with_a_used_email_is_a_conflict()
    {
        var user = await UserAsync();

        await Assert.ThrowsAsync<ConflictException>(() => WithServiceAsync(s => s.SignupAsync(new SignupRequestDto
        {
            FullName = "Someone Else", EmployeeCode = "9002", Email = user.Email.ToUpperInvariant(),
            Password = TestData.Password, Role = UserRole.Agent, DepartmentId = user.DepartmentId!.Value
        })));
    }

    [Fact]
    public async Task Sign_up_creates_a_pending_account()
    {
        await using var db = _database.CreateContext();
        var department = await TestData.AddDepartmentAsync(db);

        await WithServiceAsync(s => s.SignupAsync(new SignupRequestDto
        {
            FullName = "New Agent", EmployeeCode = "9003", Email = "New.Agent@PetroVision.test",
            Password = TestData.Password, Role = UserRole.Agent, DepartmentId = department.Id
        }));

        var created = await db.Users.SingleAsync(u => u.EmployeeCode == "9003");
        Assert.Equal(UserStatus.Pending, created.Status);
        Assert.Equal("new.agent@petrovision.test", created.Email);
        Assert.Equal(_time.UtcNow(), created.CreatedAt);
    }

    // ---------- forgot / reset password ----------

    [Fact]
    public async Task Reset_code_lets_the_user_set_a_new_password()
    {
        var user = await UserAsync();
        await ForgotAsync(user);

        await ResetAsync(user, _email.LastResetCode, "NewPassw0rd!");

        await Assert.ThrowsAsync<InvalidCredentialsException>(() => LoginAsync(user.Email, TestData.Password));
        var response = await LoginAsync(user.Email, "NewPassw0rd!");
        Assert.Equal(user.Id, response.User.Id);
    }

    [Fact]
    public async Task Reset_rotates_the_security_stamp()
    {
        var user = await UserAsync();
        await ForgotAsync(user);

        await ResetAsync(user, _email.LastResetCode);

        await using var db = _database.CreateContext();
        Assert.NotEqual(user.SecurityStamp, (await db.Users.SingleAsync(u => u.Id == user.Id)).SecurityStamp);
    }

    [Fact]
    public async Task Code_expires_after_15_minutes()
    {
        var user = await UserAsync();
        await ForgotAsync(user);
        var code = _email.LastResetCode;

        _time.Advance(TimeSpan.FromMinutes(15) + TimeSpan.FromSeconds(1));

        await Assert.ThrowsAsync<BadRequestException>(() => ResetAsync(user, code));
    }

    [Fact]
    public async Task A_new_code_is_not_sent_again_within_a_minute()
    {
        var user = await UserAsync();

        await ForgotAsync(user);
        _time.Advance(TimeSpan.FromSeconds(30));
        await ForgotAsync(user);
        Assert.Single(_email.Sent);

        _time.Advance(TimeSpan.FromSeconds(31));
        await ForgotAsync(user);
        Assert.Equal(2, _email.Sent.Count);
    }

    [Fact]
    public async Task Five_wrong_codes_burn_the_code()
    {
        var user = await UserAsync();
        await ForgotAsync(user);
        var code = _email.LastResetCode;

        for (var i = 0; i < 5; i++)
            await Assert.ThrowsAsync<BadRequestException>(() => ResetAsync(user, WrongCode(code)));

        // Even the right code is useless now: the user must ask for a new one.
        await Assert.ThrowsAsync<BadRequestException>(() => ResetAsync(user, code));
    }

    [Fact]
    public async Task Forgot_password_answers_the_same_for_unknown_accounts_and_sends_nothing()
    {
        var response = await WithServiceAsync(s => s.ForgotPasswordAsync(new ForgotPasswordDto { Identifier = "nobody@petrovision.test" }));

        Assert.StartsWith("If the account exists", response.Message);
        Assert.Empty(_email.Sent);
    }

    [Fact]
    public async Task Forgot_password_emails_the_code_as_text_and_html()
    {
        var user = await UserAsync();

        await ForgotAsync(user);

        var email = Assert.Single(_email.Sent);
        Assert.Equal(user.Email, email.To);
        Assert.Contains(_email.LastResetCode, email.HtmlBody);
        Assert.Contains("15 minutes", email.TextBody);
    }

    [Fact]
    public async Task Forgot_password_gives_the_usual_answer_when_the_email_cannot_be_sent()
    {
        var user = await UserAsync();
        _email.Fail = true;

        var response = await ForgotAsync(user);

        // Same as for an unknown account: an SMTP failure must not reveal that the account exists.
        Assert.StartsWith("If the account exists", response.Message);
    }
}
