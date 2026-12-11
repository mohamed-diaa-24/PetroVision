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

// Sign-up review by the department manager, and sending a request again after a rejection.
public sealed class SignupReviewTests : IDisposable
{
    private const string SignInUrl = "https://petrovision.example.com/sign-in";
    private readonly TestDatabase _database = new();
    private readonly FakeTimeProvider _time = TestClock.Create();
    private readonly FakeEmailSender _email = new();
    private readonly RecordingEventNotifier _events = new();

    public void Dispose() => _database.Dispose();

    private async Task<(Department Unit, User Manager)> UnitAsync()
    {
        await using var db = _database.CreateContext();
        var unit = await TestData.AddDepartmentAsync(db);
        return (unit, await TestData.AddUserAsync(db, UserRole.Manager, unit));
    }

    private async Task<T> AsAsync<T>(User reviewer, Func<SignupReviewService, Task<T>> action)
    {
        await using var db = _database.CreateContext();
        var me = FakeCurrentUser.For(reviewer);
        return await action(new SignupReviewService(db, me, new AuditLogger(db, me, _time), _email, _events,
            NullLogger<SignupReviewService>.Instance, Options.Create(new SignupEmailSettings { SignInUrl = SignInUrl })));
    }

    private async Task<MessageResponseDto> SignUpAsync(string email = "nour@petrovision.test",
        string code = "4861", string name = "Nour A.")
    {
        await using var db = _database.CreateContext();
        var tokens = new TokenService(Options.Create(new JwtSettings { Key = new string('k', 48), ExpiryMinutes = 60 }), _time);
        var auth = new AuthService(db, tokens, new AuditLogger(db, FakeCurrentUser.Anonymous, _time), _email, _time,
            NullLogger<AuthService>.Instance, _events);
        return await auth.SignupAsync(new SignupRequestDto
        {
            FullName = name, EmployeeCode = code, Email = email, Password = "Passw0rd!"
        });
    }

    private async Task<User> OwnerAsync()
    {
        await using var db = _database.CreateContext();
        return await TestData.AddUserAsync(db, UserRole.Owner, null);
    }

    private Task<SignupRequestItemDto> RouteAsync(User owner, User applicant, Department unit)
        => AsAsync(owner, s => s.RouteAsync(applicant.Id, unit.Id));

    private async Task<User> UserByEmailAsync(string email)
    {
        await using var db = _database.CreateContext();
        return await db.Users.Include(u => u.Permissions).SingleAsync(u => u.Email == email);
    }

    [Fact]
    public async Task Approving_activates_the_account_with_the_chosen_permissions_and_emails_the_person()
    {
        var (unit, manager) = await UnitAsync();
        await SignUpAsync();
        var nour = await UserByEmailAsync("nour@petrovision.test");
        await RouteAsync(await OwnerAsync(), nour, unit);

        await AsAsync(manager, s => s.ApproveAsync(nour.Id, new() { Permissions = [PermissionType.ViewTeamLogs] }));

        var after = await UserByEmailAsync("nour@petrovision.test");
        Assert.Equal(UserStatus.Active, after.Status);
        Assert.Equal([PermissionType.ViewTeamLogs], after.Permissions.Select(p => p.Permission));
        Assert.Equal("Your PetroVision 360 account is ready", _email.Sent[^1].Subject);
        Assert.Equal("nour@petrovision.test", _email.Sent[^1].To);
    }

    [Fact]
    public async Task Rejecting_emails_the_reason_and_how_many_requests_are_left()
    {
        var (unit, manager) = await UnitAsync();
        await SignUpAsync();
        var nour = await UserByEmailAsync("nour@petrovision.test");

        await RouteAsync(await OwnerAsync(), nour, unit);
        await AsAsync(manager, s => s.RejectAsync(nour.Id, "Badge photo is unreadable"));

        var mail = _email.Sent[^1];
        Assert.Contains("Badge photo is unreadable", mail.TextBody);
        Assert.Contains("2 requests left", mail.TextBody);
        Assert.Equal(UserStatus.Rejected, (await UserByEmailAsync("nour@petrovision.test")).Status);
    }

    [Theory]
    [InlineData(UserRole.Manager, "Safety Manager")]
    [InlineData(UserRole.Agent, "Safety Agent")]
    public async Task Owner_approval_emails_the_applicant_the_assigned_access_once(UserRole role, string roleLabel)
    {
        var (unit, _) = await UnitAsync();
        var owner = await OwnerAsync();
        await SignUpAsync();
        var applicant = await UserByEmailAsync("nour@petrovision.test");
        var assignment = new ApproveSignupDto { Role = role, DepartmentId = unit.Id };

        await AsAsync(owner, service => service.ApproveAsync(applicant.Id, assignment));
        await Assert.ThrowsAsync<NotFoundException>(() => AsAsync(owner, service => service.ApproveAsync(applicant.Id, assignment)));

        var updated = await UserByEmailAsync(applicant.Email);
        Assert.Equal(UserStatus.Active, updated.Status);
        Assert.Equal(role, updated.Role);
        Assert.Equal(unit.Id, updated.DepartmentId);
        var email = Assert.Single(_email.Sent);
        Assert.Equal(applicant.Email, email.To);
        Assert.Contains($"Role: {roleLabel}", email.TextBody);
        Assert.Contains($"Department: {unit.Name}", email.TextBody);
        Assert.Contains($"href=\"{SignInUrl}\"", email.HtmlBody);
        Assert.DoesNotContain("Passw0rd!", email.TextBody + email.HtmlBody);
    }

    [Fact]
    public async Task A_failing_email_does_not_undo_the_decision()
    {
        var (unit, manager) = await UnitAsync();
        await SignUpAsync();
        var nour = await UserByEmailAsync("nour@petrovision.test");
        await RouteAsync(await OwnerAsync(), nour, unit);
        _email.Fail = true;

        await AsAsync(manager, s => s.ApproveAsync(nour.Id, new()));

        Assert.Equal(UserStatus.Active, (await UserByEmailAsync("nour@petrovision.test")).Status);
    }

    [Fact]
    public async Task A_rejected_person_can_send_the_request_again_up_to_three_times()
    {
        var (unit, manager) = await UnitAsync();
        await SignUpAsync();

        var owner = await OwnerAsync();
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            var user = await UserByEmailAsync("nour@petrovision.test");
            Assert.Equal(attempt, user.SignupAttempts);
            Assert.Equal(UserStatus.Pending, user.Status);
            Assert.Null(user.DepartmentId);
            await RouteAsync(owner, user, unit);
            await AsAsync(manager, s => s.RejectAsync(user.Id, "Wrong employee ID"));

            if (attempt < 3) await SignUpAsync(code: $"486{attempt}", name: "Nour Ahmed");
        }

        var refused = await Assert.ThrowsAsync<ConflictException>(() => SignUpAsync());
        Assert.Contains("rejected 3 times", refused.Message);
        Assert.Contains("You cannot send another request", _email.Sent[^1].TextBody);
    }

    [Fact]
    public async Task Sending_again_updates_the_same_request_and_the_reviewer_sees_it_as_new()
    {
        var (unit, manager) = await UnitAsync();
        await SignUpAsync();
        var first = await UserByEmailAsync("nour@petrovision.test");
        var owner = await OwnerAsync();
        await RouteAsync(owner, first, unit);
        await AsAsync(manager, s => s.RejectAsync(first.Id, "Wrong employee ID"));
        _time.Advance(TimeSpan.FromHours(3));

        await SignUpAsync(code: "4999", name: "Nour Ahmed");

        await Assert.ThrowsAsync<NotFoundException>(() => AsAsync(manager, s => s.GetByIdAsync(first.Id)));
        var request = await AsAsync(owner, s => s.GetByIdAsync(first.Id));
        Assert.Equal("Nour Ahmed", request.FullName);
        Assert.Equal("4999", request.EmployeeCode);
        Assert.Equal(2, request.Attempt);
        Assert.Equal(_time.GetUtcNow().UtcDateTime, request.AppliedAt);
        Assert.Null((await UserByEmailAsync("nour@petrovision.test")).StatusReason);
    }

    [Fact]
    public async Task An_active_or_pending_account_still_blocks_its_email()
    {
        await SignUpAsync();

        var pending = await Assert.ThrowsAsync<ConflictException>(() => SignUpAsync(code: "5000"));
        Assert.Equal("This email is already registered.", pending.Message);
    }

    [Fact]
    public async Task Sending_again_cannot_take_someone_elses_employee_id()
    {
        var (unit, manager) = await UnitAsync();
        await SignUpAsync();
        await SignUpAsync(email: "youssef@petrovision.test", code: "4852");
        var nour = await UserByEmailAsync("nour@petrovision.test");
        await RouteAsync(await OwnerAsync(), nour, unit);
        await AsAsync(manager, s => s.RejectAsync(nour.Id, "Wrong employee ID"));

        var taken = await Assert.ThrowsAsync<ConflictException>(() => SignUpAsync(code: "4852"));
        Assert.Equal("This employee code is already registered.", taken.Message);
    }

    [Fact]
    public async Task Managers_see_their_counters_change_when_a_request_is_sent_or_decided()
    {
        var (unit, manager) = await UnitAsync();
        await SignUpAsync();
        var nour = await UserByEmailAsync("nour@petrovision.test");
        await RouteAsync(await OwnerAsync(), nour, unit);
        await AsAsync(manager, s => s.ApproveAsync(nour.Id, new()));

        Assert.Equal(3, _events.Events.Count(e => e == "TeamRequestsChangedAsync"));
    }

    [Fact]
    public async Task A_manager_cannot_open_another_departments_request()
    {
        var (unit, _) = await UnitAsync();
        var (_, otherManager) = await UnitAsync();
        await SignUpAsync();
        var nour = await UserByEmailAsync("nour@petrovision.test");

        await RouteAsync(await OwnerAsync(), nour, unit);
        await Assert.ThrowsAsync<NotFoundException>(() => AsAsync(otherManager, s => s.GetByIdAsync(nour.Id)));
    }
}
