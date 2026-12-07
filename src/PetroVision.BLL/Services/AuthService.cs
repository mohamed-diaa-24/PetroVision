using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PetroVision.BLL.DTOs;
using PetroVision.BLL.Email;
using PetroVision.BLL.Exceptions;
using PetroVision.BLL.Interfaces;
using PetroVision.BLL.Rules;
using PetroVision.DAL.Context;
using PetroVision.DAL.Entities;
using PetroVision.DAL.Enums;

namespace PetroVision.BLL.Services;

public class AuthService : IAuthService
{
    private static readonly TimeSpan ResetCodeLifetime = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan ResetCodeResendDelay = TimeSpan.FromMinutes(1);
    private const int MaxResetAttempts = 5;

    private readonly PetroVisionDbContext _db;
    private readonly ITokenService _tokens;
    private readonly IAuditLogger _audit;
    private readonly IEmailSender _email;
    private readonly TimeProvider _time;
    private readonly ILogger<AuthService> _logger;
    private readonly IEventNotifier _events;

    private DateTime UtcNow => _time.GetUtcNow().UtcDateTime;

    public AuthService(PetroVisionDbContext db, ITokenService tokens, IAuditLogger audit, IEmailSender email, TimeProvider time,
        ILogger<AuthService> logger, IEventNotifier events)
    {
        _events = events;
        _db = db;
        _tokens = tokens;
        _audit = audit;
        _email = email;
        _time = time;
        _logger = logger;
    }

    public async Task<LoginResponseDto> LoginAsync(LoginRequestDto request)
    {
        var user = await FindByIdentifierAsync(request.Identifier);

        if (user is null || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
            throw new InvalidCredentialsException();

        switch (user.Status)
        {
            case UserStatus.Pending:
                throw new ForbiddenException(user.Role == UserRole.Manager
                    ? "Your account is awaiting the owner's approval."
                    : "Your account is awaiting your manager's approval.");
            case UserStatus.Rejected:
                var left = SignupRules.MaxAttempts - user.SignupAttempts;
                throw new ForbiddenException(
                    (string.IsNullOrEmpty(user.StatusReason)
                        ? "Your sign-up request was rejected."
                        : $"Your sign-up request was rejected: {user.StatusReason}")
                    + (left > 0 ? $" You can send a new request from Sign up ({left} left)." : ""));
            case UserStatus.Expired:
                throw new ForbiddenException("Your account has expired. Please contact your manager.");
        }

        user.LastActiveAt = UtcNow;
        await _db.SaveChangesAsync();

        return CreateLoginResponse(user);
    }

    public async Task<MessageResponseDto> SignupAsync(SignupRequestDto request)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var code = request.EmployeeCode.Trim();

        if (request.Role == UserRole.Owner)
            throw new BadRequestException("Owner accounts cannot be requested through sign-up.");

        if (!await _db.Departments.AnyAsync(d => d.Id == request.DepartmentId))
            throw new BadRequestException("Department not found.");

        // A rejected request may be sent again from the same email (SignupRules.MaxAttempts in total).
        // Any other account with this email is a real conflict.
        var previous = await _db.Users.Include(u => u.Permissions).FirstOrDefaultAsync(u => u.Email == email);
        if (previous is not null && previous.Status != UserStatus.Rejected)
            throw new ConflictException("This email is already registered.");

        if (previous is not null && previous.SignupAttempts >= SignupRules.MaxAttempts)
            throw new ConflictException(
                $"This email was rejected {SignupRules.MaxAttempts} times and cannot send another request. Please contact your department manager.");

        if (await _db.Users.AnyAsync(u => u.EmployeeCode == code && (previous == null || u.Id != previous.Id)))
            throw new ConflictException("This employee code is already registered.");

        var user = previous ?? new User();
        user.FullName = request.FullName.Trim();
        user.EmployeeCode = code;
        user.Email = email;
        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password);
        user.Role = request.Role;
        user.Status = UserStatus.Pending;
        user.StatusReason = null;
        user.DepartmentId = request.DepartmentId;
        user.CreatedAt = UtcNow;   // "Applied": the reviewer sees when this request was sent

        if (previous is null)
        {
            _db.Users.Add(user);
        }
        else
        {
            user.SignupAttempts++;
            user.SecurityStamp = Guid.NewGuid().ToString("N");
            _db.AgentPermissions.RemoveRange(user.Permissions);
        }

        await _db.SaveChangesAsync();

        if (user.DepartmentId is int departmentId && user.Role == UserRole.Agent)
            await _events.TryNotifyAsync(_logger, "TeamRequestsChanged", n => n.TeamRequestsChangedAsync(departmentId, "signup"));

        return new MessageResponseDto
        {
            Message = request.Role == UserRole.Manager
                ? "Sign-up request submitted. Waiting for the owner's approval."
                : "Sign-up request submitted. Waiting for your department manager's approval."
        };
    }

    public async Task<UserDto> GetProfileAsync(int userId)
    {
        var user = await _db.Users
            .AsNoTracking()
            .Include(u => u.Permissions)
            .Include(u => u.Department)
            .FirstOrDefaultAsync(u => u.Id == userId)
            ?? throw new NotFoundException("User not found.");

        return ToDto(user);
    }

    public async Task<UserDto> UpdateProfileAsync(int userId, UpdateProfileDto dto)
    {
        var user = await LoadUserAsync(userId);
        var fullName = Regex.Replace(dto.FullName.Trim(), @"\s+", " ");
        var email = dto.Email.Trim().ToLowerInvariant();

        if (fullName.Length < 3)
            throw new BadRequestException("Enter a name with at least three characters.");

        if (fullName == user.FullName && email == user.Email)
            return ToDto(user);

        if (email != user.Email)
        {
            if (string.IsNullOrEmpty(dto.CurrentPassword) || !BCrypt.Net.BCrypt.Verify(dto.CurrentPassword, user.PasswordHash))
                throw new BadRequestException("Enter your current password to change your email.");
            if (await _db.Users.AnyAsync(u => u.Id != userId && u.Email == email))
                throw new ConflictException("This email is already registered.");

            ClearResetCode(user);
        }

        user.FullName = fullName;
        user.Email = email;

        _audit.Add(AuditAction.ProfileUpdated, nameof(User), user.Id, user.FullName);
        await _db.SaveChangesAsync();

        return ToDto(user);
    }

    // Returns a fresh token: the password change rotates the security stamp,
    // which signs out every other session.
    public async Task<LoginResponseDto> ChangePasswordAsync(int userId, ChangePasswordDto dto)
    {
        var user = await LoadUserAsync(userId);

        if (dto.NewPassword.Length < 8 || Encoding.UTF8.GetByteCount(dto.NewPassword) > 72 ||
            dto.NewPassword.Trim() != dto.NewPassword ||
            !Regex.IsMatch(dto.NewPassword, @"\p{Lu}") || !Regex.IsMatch(dto.NewPassword, @"\p{Ll}") ||
            !Regex.IsMatch(dto.NewPassword, "[0-9]"))
            throw new BadRequestException("Use at least eight characters, with uppercase, lowercase and a number, up to 72 UTF-8 bytes and no outer spaces.");

        if (!BCrypt.Net.BCrypt.Verify(dto.CurrentPassword, user.PasswordHash))
            throw new BadRequestException("Current password is incorrect.");

        if (dto.CurrentPassword == dto.NewPassword)
            throw new BadRequestException("The new password must be different from the current one.");

        SetPassword(user, dto.NewPassword);

        _audit.Add(AuditAction.PasswordChanged, nameof(User), user.Id, user.FullName);
        await _db.SaveChangesAsync();

        return CreateLoginResponse(user);
    }

    // Always answers the same way, so it cannot be used to find out which accounts exist.
    public async Task<MessageResponseDto> ForgotPasswordAsync(ForgotPasswordDto dto)
    {
        var response = new MessageResponseDto
        {
            Message = "If the account exists, a 6-digit code was sent to its email. It is valid for 15 minutes."
        };

        var user = await FindByIdentifierAsync(dto.Identifier);
        if (user is null || user.Status != UserStatus.Active) return response;

        var now = UtcNow;
        var issuedAt = user.PasswordResetExpiresAt - ResetCodeLifetime;
        if (issuedAt.HasValue && now - issuedAt.Value < ResetCodeResendDelay) return response;

        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        user.PasswordResetCodeHash = BCrypt.Net.BCrypt.HashPassword(code);
        user.PasswordResetExpiresAt = now + ResetCodeLifetime;
        user.PasswordResetAttempts = 0;
        await _db.SaveChangesAsync();

        try
        {
            await _email.SendAsync(EmailTemplates.PasswordResetCode(user.Email, user.FullName, code, ResetCodeLifetime));
        }
        catch (Exception ex)
        {
            // Same answer as for an unknown account: a failure must not reveal that this one exists.
            // The user can ask for a new code after the resend delay.
            _logger.LogError(ex, "Password reset email to user {UserId} could not be sent", user.Id);
        }

        return response;
    }

    public async Task<MessageResponseDto> ResetPasswordAsync(ResetPasswordDto dto)
    {
        const string invalid = "Invalid or expired code.";

        var user = await FindByIdentifierAsync(dto.Identifier);
        if (user is null || user.Status != UserStatus.Active
            || user.PasswordResetCodeHash is null || user.PasswordResetExpiresAt < UtcNow)
            throw new BadRequestException(invalid);

        if (!BCrypt.Net.BCrypt.Verify(dto.Code, user.PasswordResetCodeHash))
        {
            user.PasswordResetAttempts++;
            if (user.PasswordResetAttempts >= MaxResetAttempts) ClearResetCode(user);   // ask for a new code
            await _db.SaveChangesAsync();
            throw new BadRequestException(invalid);
        }

        SetPassword(user, dto.NewPassword);

        _audit.Add(AuditAction.PasswordReset, nameof(User), user.Id, user.FullName,
            departmentId: user.DepartmentId, actorUserId: user.Id);
        await _db.SaveChangesAsync();

        return new MessageResponseDto { Message = "Password changed. You can log in with the new password." };
    }

    // ---------- helpers ----------
    private async Task<User?> FindByIdentifierAsync(string identifier)
    {
        identifier = identifier.Trim();
        var query = _db.Users.Include(u => u.Permissions).Include(u => u.Department);

        return identifier.Contains('@')
            ? await query.FirstOrDefaultAsync(u => u.Email == identifier.ToLowerInvariant())
            : await query.FirstOrDefaultAsync(u => u.EmployeeCode == identifier);
    }

    private async Task<User> LoadUserAsync(int userId)
        => await _db.Users
               .Include(u => u.Permissions)
               .Include(u => u.Department)
               .FirstOrDefaultAsync(u => u.Id == userId)
           ?? throw new NotFoundException("User not found.");

    private static void SetPassword(User user, string newPassword)
    {
        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(newPassword);
        user.MustChangePassword = false;
        user.SecurityStamp = Guid.NewGuid().ToString("N");
        ClearResetCode(user);
    }

    private static void ClearResetCode(User user)
    {
        user.PasswordResetCodeHash = null;
        user.PasswordResetExpiresAt = null;
        user.PasswordResetAttempts = 0;
    }

    private LoginResponseDto CreateLoginResponse(User user)
    {
        var (token, expiresAt) = _tokens.CreateToken(user);
        return new LoginResponseDto { Token = token, ExpiresAt = expiresAt, User = ToDto(user) };
    }

    private static UserDto ToDto(User user) => new()
    {
        Id = user.Id,
        FullName = user.FullName,
        EmployeeCode = user.EmployeeCode,
        Email = user.Email,
        Role = user.Role.ToString(),
        DepartmentId = user.DepartmentId,
        DepartmentName = user.Department?.Name,
        MustChangePassword = user.MustChangePassword,
        ProfilePhotoVersion = user.ProfilePhotoVersion,
        Permissions = user.Permissions.Select(p => p.Permission.ToString()).ToList()
    };
}
