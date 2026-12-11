using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PetroVision.BLL.DTOs;
using PetroVision.BLL.Email;
using PetroVision.BLL.Exceptions;
using PetroVision.BLL.Interfaces;
using PetroVision.BLL.Rules;
using PetroVision.BLL.Settings;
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
    private readonly Uri? _signInUrl;

    public SignupReviewService(PetroVisionDbContext db, ICurrentUser user, IAuditLogger audit, IEmailSender email,
        IEventNotifier events, ILogger<SignupReviewService> logger, IOptions<SignupEmailSettings> emailSettings)
    {
        _db = db;
        _user = user;
        _audit = audit;
        _email = email;
        _events = events;
        _logger = logger;
        _signInUrl = emailSettings.Value.GetSignInUri();
    }

    // The pending users this reviewer is allowed to decide on.
    private IQueryable<User> Reviewable()
    {
        var pending = _db.Users.Where(u => u.Status == UserStatus.Pending);

        if (_user.Role == "Owner")
            return pending.Where(u => u.Role != UserRole.Owner);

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

    public async Task<SignupRequestItemDto> ApproveAsync(int userId, ApproveSignupDto assignment)
    {
        var user = await LoadAsync(userId);

        var previousDepartment = RoutedDepartment(user);
        if (_user.Role == nameof(UserRole.Owner))
        {
            if (assignment.Role is not (UserRole.Agent or UserRole.Manager) || assignment.DepartmentId is not int departmentId)
                throw new BadRequestException("Choose a role and department before approving the request.");

            user.Department = await GetDepartmentAsync(departmentId);
            user.DepartmentId = departmentId;
            user.Role = assignment.Role.Value;
        }
        else if ((assignment.Role is not null && assignment.Role != UserRole.Agent) ||
                 (assignment.DepartmentId is not null && assignment.DepartmentId != user.DepartmentId))
        {
            throw new ForbiddenException("You can only approve Safety Agents assigned to your department.");
        }

        var permissions = assignment.Permissions;
        if (user.Role == UserRole.Manager && permissions.Count > 0)
            throw new BadRequestException("Individual permissions apply only to Safety Agents.");

        user.Status = UserStatus.Active;
        user.StatusReason = null;

        _db.AgentPermissions.RemoveRange(user.Permissions);
        if (user.Role == UserRole.Agent)
        {
            foreach (var p in permissions.Distinct())
                user.Permissions.Add(new AgentPermission { Permission = p });
        }

        _audit.Add(AuditAction.SignupApproved, nameof(User), user.Id, $"{user.FullName} ({user.EmployeeCode})",
            user.Role == UserRole.Agent && permissions.Count > 0
                ? "Permissions: " + string.Join(", ", permissions.Distinct())
                : $"Role: {user.Role}",
            user.DepartmentId);
        await SaveDecisionAsync(user);

        await AfterDecisionAsync(user,
            EmailTemplates.SignupApproved(user.Email, user.FullName, user.Role, user.Department?.Name, _signInUrl),
            previousDepartment);
        return ToDto(user);
    }

    public async Task<SignupRequestItemDto> RouteAsync(int userId, int departmentId)
    {
        if (_user.Role != nameof(UserRole.Owner))
            throw new ForbiddenException("Only the facility owner can route access requests.");

        var user = await LoadAsync(userId);
        var previousDepartment = RoutedDepartment(user);
        if (previousDepartment == departmentId)
            return ToDto(user);

        var department = await GetDepartmentAsync(departmentId);
        if (!await _db.Users.AnyAsync(u => u.DepartmentId == departmentId && u.Role == UserRole.Manager && u.Status == UserStatus.Active))
            throw new BadRequestException("This department needs an active Safety Manager before it can review requests.");

        user.Role = UserRole.Agent;
        user.Department = department;
        user.DepartmentId = departmentId;
        _audit.Add(AuditAction.SignupRouted, nameof(User), user.Id, $"{user.FullName} ({user.EmployeeCode})",
            $"Assigned to {department.Name} for manager review", departmentId);
        await SaveDecisionAsync(user);
        await NotifyAsync(previousDepartment, departmentId);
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
        await SaveDecisionAsync(user);

        await AfterDecisionAsync(user, EmailTemplates.SignupRejected(user.Email, user.FullName, user.StatusReason!,
            SignupRules.MaxAttempts - user.SignupAttempts), RoutedDepartment(user));
        return ToDto(user);
    }

    // The decision is saved: tell the person by email and refresh the managers' counters.
    // Neither may undo the decision, so failures are only logged.
    private async Task AfterDecisionAsync(User user, EmailMessage message, int? previousDepartment)
    {
        try
        {
            await _email.SendAsync(message);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Sign-up decision email to user {UserId} could not be sent", user.Id);
        }

        await NotifyAsync(previousDepartment, RoutedDepartment(user));
    }

    private async Task NotifyAsync(int? previousDepartment, int? currentDepartment)
    {
        await _events.TryNotifyAsync(_logger, "TeamRequestsChanged", n => n.TeamRequestsChangedAsync(currentDepartment ?? previousDepartment, "signup"));
        if (previousDepartment is int previous && currentDepartment is int current && previous != current)
            await _events.TryNotifyAsync(_logger, "TeamRequestsChanged", n => n.TeamRequestsChangedAsync(previous, "signup"));
    }

    private async Task<Department> GetDepartmentAsync(int departmentId)
        => await _db.Departments.FindAsync(departmentId) ?? throw new BadRequestException("Department not found.");

    private async Task SaveDecisionAsync(User user)
    {
        user.SecurityStamp = Guid.NewGuid().ToString("N");
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException("This request changed while you were reviewing it. Reload it and try again.");
        }
    }

    private static int? RoutedDepartment(User user) => user.Role == UserRole.Agent ? user.DepartmentId : null;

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
