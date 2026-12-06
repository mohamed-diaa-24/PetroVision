using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using PetroVision.BLL.DTOs;
using PetroVision.BLL.Exceptions;
using PetroVision.BLL.Interfaces;
using PetroVision.DAL.Context;
using PetroVision.DAL.Entities;
using PetroVision.DAL.Enums;

namespace PetroVision.BLL.Services;

public class AgentService : IAgentService
{
    // Last request within this window = "online".
    private static readonly TimeSpan OnlineWindow = TimeSpan.FromMinutes(5);

    private readonly PetroVisionDbContext _db;
    private readonly ICurrentUser _user;
    private readonly IAuditLogger _audit;
    private readonly TimeProvider _time;

    private DateTime UtcNow => _time.GetUtcNow().UtcDateTime;

    public AgentService(PetroVisionDbContext db, ICurrentUser user, IAuditLogger audit, TimeProvider time)
    {
        _db = db;
        _user = user;
        _audit = audit;
        _time = time;
    }

    private int DepartmentId => _user.DepartmentId
        ?? throw new ForbiddenException("Your account is not assigned to a department yet.");

    private IQueryable<User> Agents()
    {
        var departmentId = DepartmentId;
        return _db.Users.Include(u => u.Permissions)
            .Where(u => u.Role == UserRole.Agent && u.DepartmentId == departmentId);
    }

    private async Task<User> LoadAsync(int id)
        => await Agents().FirstOrDefaultAsync(u => u.Id == id)
           ?? throw new NotFoundException("Agent not found.");

    public async Task<List<AgentDto>> GetAllAsync(UserStatus? status)
    {
        var query = Agents().AsNoTracking();

        // Pending / rejected people are sign-up requests, not team members.
        query = status.HasValue
            ? query.Where(u => u.Status == status.Value)
            : query.Where(u => u.Status == UserStatus.Active || u.Status == UserStatus.Expired);

        var agents = await query.OrderBy(u => u.FullName).ToListAsync();
        return agents.Select(ToDto).ToList();
    }

    public async Task<AgentDetailDto> GetByIdAsync(int id)
    {
        var agent = await Agents().AsNoTracking().Include(u => u.Department).FirstOrDefaultAsync(u => u.Id == id)
            ?? throw new NotFoundException("Agent not found.");

        var detail = new AgentDetailDto
        {
            Department = agent.Department?.Name,
            HandledIncidents = await _db.Incidents.CountAsync(i => i.HandlerId == agent.Id)
        };
        Fill(detail, agent);
        return detail;
    }

    public async Task<CreatedAgentDto> CreateAsync(CreateAgentDto dto)
    {
        var departmentId = DepartmentId;
        var email = dto.Email.Trim().ToLowerInvariant();
        var code = dto.EmployeeCode.Trim();

        if (await _db.Users.AnyAsync(u => u.EmployeeCode == code))
            throw new ConflictException("Employee ID already used.");

        if (await _db.Users.AnyAsync(u => u.Email == email))
            throw new ConflictException("This email is already registered.");

        var temporaryPassword = GenerateTemporaryPassword();
        var agent = new User
        {
            FullName = dto.FullName.Trim(),
            EmployeeCode = code,
            Email = email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(temporaryPassword),
            Role = UserRole.Agent,
            Status = UserStatus.Active,
            DepartmentId = departmentId,
            MustChangePassword = true,
            Permissions = dto.Permissions.Distinct().Select(p => new AgentPermission { Permission = p }).ToList(),
            CreatedAt = UtcNow
        };

        _db.Users.Add(agent);
        await _db.SaveChangesAsync();

        _audit.Add(AuditAction.AgentCreated, nameof(User), agent.Id, $"{agent.FullName} ({agent.EmployeeCode})",
            agent.Permissions.Count > 0 ? "Permissions: " + string.Join(", ", agent.Permissions.Select(p => p.Permission)) : null);
        await _db.SaveChangesAsync();

        return new CreatedAgentDto { Agent = ToDto(agent), TemporaryPassword = temporaryPassword };
    }

    public async Task<AgentDto> SetPermissionsAsync(int id, List<PermissionType> permissions)
    {
        var agent = await LoadAsync(id);
        EnsureActive(agent);

        if (ReplacePermissions(agent, permissions))
        {
            _audit.Add(AuditAction.PermissionsUpdated, nameof(User), agent.Id, agent.FullName, DescribePermissions(permissions));
            await _db.SaveChangesAsync();
        }

        return ToDto(agent);
    }

    // Permissions tab: every changed row in one save. One unknown or expired agent rejects the whole save,
    // so the table never ends up half applied.
    public async Task<List<AgentDto>> SetTeamPermissionsAsync(UpdateTeamPermissionsDto dto)
    {
        var ids = dto.Agents.Select(a => a.AgentId).ToList();
        if (ids.Distinct().Count() != ids.Count)
            throw new BadRequestException("Each agent can appear only once.");

        var agents = await Agents().Where(u => ids.Contains(u.Id)).ToListAsync();
        if (agents.Count != ids.Count)
            throw new NotFoundException("Agent not found.");

        foreach (var agent in agents) EnsureActive(agent);

        foreach (var change in dto.Agents)
        {
            var agent = agents.First(a => a.Id == change.AgentId);
            if (ReplacePermissions(agent, change.Permissions))
                _audit.Add(AuditAction.PermissionsUpdated, nameof(User), agent.Id, agent.FullName, DescribePermissions(change.Permissions));
        }

        await _db.SaveChangesAsync();
        return agents.OrderBy(a => a.FullName).Select(ToDto).ToList();
    }

    public async Task<AgentDto> EndServiceAsync(int id)
    {
        var agent = await LoadAsync(id);
        if (agent.Status != UserStatus.Active)
            throw new ConflictException("Only active agents can be ended.");

        agent.Status = UserStatus.Expired;
        agent.SecurityStamp = NewStamp();   // signs the agent out everywhere

        _audit.Add(AuditAction.ServiceEnded, nameof(User), agent.Id, agent.FullName);
        await _db.SaveChangesAsync();

        return ToDto(agent);
    }

    public async Task<AgentDto> ReactivateAsync(int id)
    {
        var agent = await LoadAsync(id);
        if (agent.Status != UserStatus.Expired)
            throw new ConflictException("Only expired agents can be reactivated.");

        agent.Status = UserStatus.Active;
        agent.SecurityStamp = NewStamp();

        _audit.Add(AuditAction.AccountReactivated, nameof(User), agent.Id, agent.FullName);
        await _db.SaveChangesAsync();

        return ToDto(agent);
    }

    // ---------- helpers ----------
    // Returns false when the agent already had exactly these permissions: nothing is saved and the
    // agent stays signed in. Saving an unchanged row used to sign the agent out for nothing.
    private bool ReplacePermissions(User agent, IEnumerable<PermissionType> permissions)
    {
        var wanted = permissions.Distinct().ToList();
        var removed = agent.Permissions.Where(p => !wanted.Contains(p.Permission)).ToList();
        var added = wanted.Where(p => agent.Permissions.All(x => x.Permission != p)).ToList();
        if (removed.Count == 0 && added.Count == 0) return false;

        _db.AgentPermissions.RemoveRange(removed);
        foreach (var p in removed) agent.Permissions.Remove(p);
        foreach (var p in added) agent.Permissions.Add(new AgentPermission { Permission = p });

        agent.SecurityStamp = NewStamp();   // old token loses the old permission claims
        return true;
    }

    private static void EnsureActive(User agent)
    {
        if (agent.Status != UserStatus.Active)
            throw new ConflictException($"{agent.FullName}'s account is expired. Reactivate it before changing permissions.");
    }

    private static string DescribePermissions(List<PermissionType> permissions)
        => permissions.Count == 0 ? "No permissions" : "Permissions: " + string.Join(", ", permissions.Distinct());

    private static string NewStamp() => Guid.NewGuid().ToString("N");

    private static string GenerateTemporaryPassword()
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789";
        var body = RandomNumberGenerator.GetString(chars, 8);
        return $"PV-{body}!";
    }

    private AgentDto ToDto(User u)
    {
        var dto = new AgentDto();
        Fill(dto, u);
        return dto;
    }

    private void Fill(AgentDto dto, User u)
    {
        dto.Id = u.Id;
        dto.FullName = u.FullName;
        dto.EmployeeCode = u.EmployeeCode;
        dto.Email = u.Email;
        dto.Status = u.Status;
        dto.IsOnline = u.Status == UserStatus.Active && u.LastActiveAt.HasValue
                       && UtcNow - u.LastActiveAt.Value <= OnlineWindow;
        dto.LastActiveAt = u.LastActiveAt;
        dto.CreatedAt = u.CreatedAt;
        dto.Permissions = u.Permissions.Select(p => p.Permission).OrderBy(p => p).ToList();
    }
}
