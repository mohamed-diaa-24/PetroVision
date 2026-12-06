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

public class SignupReviewService : ISignupReviewService
{
    private readonly PetroVisionDbContext _db;
    private readonly ICurrentUser _user;
    private readonly IAuditLogger _audit;
    private readonly IEmailSender _email;
    private readonly IEventNotifier _events;
    private readonly ILogger<SignupReviewService> _logger;

    public SignupReviewService(PetroVisionDbContext db, ICurrentUser user, IAuditLogger audit, IEmailSender email,
        IEventNotifier events, ILogger<SignupReviewService> logger)
    {
        _db = db;
        _user = user;
        _audit = audit;
        _email = email;
        _events = events;
        _logger = logger;
    }

    // The pending users this reviewer is allowed to decide on.
    private IQueryable<User> Reviewable()
    {
        var pending = _db.Users.Where(u => u.Status == UserStatus.Pending);

        if (_user.Role == "Owner")
            return pending.Where(u => u.Role == UserRole.Manager);

        if (_user.Role == "Manager")
        {
            var departmentId = _user.DepartmentId
                ?? throw new ForbiddenException("Your account is not assigned to a department yet.");
            return pending.Where(u => u.Role == UserRole.Agent && u.DepartmentId == departmentId);
        }

        throw new ForbiddenException("Only managers and the owner review sign-up requests.");
    }

    public async Task<List<SignupRequestItemDto>> GetPendingAsync()
    {
        var users = await Reviewable().AsNoTracking()
            .Include(u => u.Department)
            .OrderBy(u => u.CreatedAt)
            .ToListAsync();

        return users.Select(ToDto).ToList();
    }

    public async Task<SignupRequestItemDto> GetByIdAsync(int userId)
        => ToDto(await Reviewable().AsNoTracking().Include(u => u.Department).FirstOrDefaultAsync(u => u.Id == userId)
                 ?? throw new NotFoundException("Sign-up request not found."));

    public async Task<SignupRequestItemDto> ApproveAsync(int userId, List<PermissionType> permissions)
    {
        var user = await LoadAsync(userId);

        user.Status = UserStatus.Active;
        user.StatusReason = null;
        user.SecurityStamp = Guid.NewGuid().ToString("N");

        if (user.Role == UserRole.Agent)
        {
            _db.AgentPermissions.RemoveRange(user.Permissions);
            foreach (var p in permissions.Distinct())
                user.Permissions.Add(new AgentPermission { Permission = p });
        }

        _audit.Add(AuditAction.SignupApproved, nameof(User), user.Id, $"{user.FullName} ({user.EmployeeCode})",
            user.Role == UserRole.Agent && permissions.Count > 0
                ? "Permissions: " + string.Join(", ", permissions.Distinct())
                : $"Role: {user.Role}",
            user.DepartmentId);
        await _db.SaveChangesAsync();

        await AfterDecisionAsync(user, EmailTemplates.SignupApproved(user.Email, user.FullName, user.Role.ToString(), user.Department?.Name));
        return ToDto(user);
    }

    public async Task<SignupRequestItemDto> RejectAsync(int userId, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new BadRequestException("A rejection reason is required.");

        var user = await LoadAsync(userId);

        user.Status = UserStatus.Rejected;
        user.StatusReason = reason.Trim();

        _audit.Add(AuditAction.SignupRejected, nameof(User), user.Id, $"{user.FullName} ({user.EmployeeCode})",
            user.StatusReason, user.DepartmentId);
        await _db.SaveChangesAsync();

        await AfterDecisionAsync(user, EmailTemplates.SignupRejected(user.Email, user.FullName, user.StatusReason!,
            SignupRules.MaxAttempts - user.SignupAttempts));
        return ToDto(user);
    }

    // The decision is saved: tell the person by email and refresh the managers' counters.
    // Neither may undo the decision, so failures are only logged.
    private async Task AfterDecisionAsync(User user, EmailMessage message)
    {
        try
        {
            await _email.SendAsync(message);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Sign-up decision email to user {UserId} could not be sent", user.Id);
        }

        if (user.Role == UserRole.Agent && user.DepartmentId is int departmentId)
            await _events.TryNotifyAsync(_logger, "TeamRequestsChanged", n => n.TeamRequestsChangedAsync(departmentId, "signup"));
    }

    private async Task<User> LoadAsync(int userId)
        => await Reviewable()
               .Include(u => u.Department)
               .Include(u => u.Permissions)
               .FirstOrDefaultAsync(u => u.Id == userId)
           ?? throw new NotFoundException("Sign-up request not found.");

    private static SignupRequestItemDto ToDto(User u) => new()
    {
        UserId = u.Id,
        FullName = u.FullName,
        EmployeeCode = u.EmployeeCode,
        Email = u.Email,
        Role = u.Role,
        DepartmentId = u.DepartmentId,
        Department = u.Department?.Name,
        AppliedAt = u.CreatedAt,
        Attempt = u.SignupAttempts,
        MaxAttempts = SignupRules.MaxAttempts
    };
}
