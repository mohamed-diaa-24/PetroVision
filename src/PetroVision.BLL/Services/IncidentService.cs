using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PetroVision.BLL.DTOs;
using PetroVision.BLL.Exceptions;
using PetroVision.BLL.Interfaces;
using PetroVision.BLL.Mapping;
using PetroVision.DAL.Context;
using PetroVision.DAL.Entities;
using PetroVision.DAL.Enums;

namespace PetroVision.BLL.Services;

public class IncidentService : IIncidentService
{
    private readonly PetroVisionDbContext _db;
    private readonly ICurrentUser _user;
    private readonly IAuditLogger _audit;
    private readonly IEventNotifier _events;
    private readonly ILogger<IncidentService> _logger;
    private readonly TimeProvider _time;

    private DateTime UtcNow => _time.GetUtcNow().UtcDateTime;

    public IncidentService(PetroVisionDbContext db, ICurrentUser user, IAuditLogger audit,
        IEventNotifier events, ILogger<IncidentService> logger, TimeProvider time)
    {
        _db = db;
        _user = user;
        _audit = audit;
        _events = events;
        _logger = logger;
        _time = time;
    }

    private int DepartmentId => _user.DepartmentId
        ?? throw new ForbiddenException("Your account is not assigned to a department yet.");

    // Owner can read incidents of all departments (read-only). Everyone else: own department.
    private IQueryable<Incident> Scoped(bool forWrite = false)
    {
        if (_user.Role == "Owner" && !forWrite)
            return _db.Incidents;

        var departmentId = DepartmentId;
        return _db.Incidents.Where(i => i.Camera.DepartmentId == departmentId);
    }

    private async Task<Incident> LoadForWriteAsync(int id)
        => await Scoped(forWrite: true).FirstOrDefaultAsync(i => i.Id == id)
           ?? throw new NotFoundException("Incident not found.");

    private IOrderedQueryable<Incident> Filtered(IncidentStatus? status, IncidentType? type)
    {
        var query = Scoped().AsNoTracking();

        if (status.HasValue) query = query.Where(i => i.Status == status.Value);
        if (type.HasValue) query = query.Where(i => i.Type == type.Value);

        return query.OrderByDescending(i => i.CreatedAt).ThenByDescending(i => i.Id);
    }

    public async Task<List<IncidentDto>> GetAllAsync(IncidentStatus? status, IncidentType? type)
    {
        var incidents = await Filtered(status, type).WithDetails().ToListAsync();
        return incidents.Select(i => i.ToDto()).ToList();
    }

    public async Task<IncidentPageDto> GetPageAsync(IncidentQueryDto query, CancellationToken ct)
    {
        var filtered = Filtered(query.Status, query.Type);
        var count = await filtered.CountAsync(ct);
        var pages = (int)Math.Ceiling((double)count / query.PageSize);
        var page = Math.Min(query.Page, Math.Max(1, pages));
        var rows = await filtered.Skip((page - 1) * query.PageSize).Take(query.PageSize).WithDetails().ToListAsync(ct);
        return new IncidentPageDto(rows.Select(i => i.ToDto()).ToList(), page, query.PageSize, count, pages);
    }

    public async Task<IncidentDto> GetByIdAsync(int id)
    {
        var incident = await Scoped().AsNoTracking().WithDetails().FirstOrDefaultAsync(i => i.Id == id)
            ?? throw new NotFoundException("Incident not found.");

        return incident.ToDto();
    }

    public async Task<List<AssigneeDto>> GetAssigneesAsync()
    {
        var departmentId = DepartmentId;

        return await _db.Users
            .AsNoTracking()
            .Where(u => u.DepartmentId == departmentId
                        && u.Status == UserStatus.Active
                        && (u.Role == UserRole.Manager || u.Role == UserRole.Agent))
            .OrderBy(u => u.FullName)
            .Select(u => new AssigneeDto { Id = u.Id, FullName = u.FullName, Role = u.Role.ToString() })
            .ToListAsync();
    }

    public async Task<IncidentDto> CreateAsync(CreateIncidentDto dto)
    {
        var departmentId = DepartmentId;

        var camera = await _db.Cameras
            .FirstOrDefaultAsync(c => c.Id == dto.CameraId && c.DepartmentId == departmentId && !c.IsDeleted)
            ?? throw new NotFoundException("Camera not found.");

        var incident = new Incident
        {
            CameraId = camera.Id,
            Type = dto.Type,
            Status = IncidentStatus.Active,
            Note = string.IsNullOrWhiteSpace(dto.Note) ? null : dto.Note.Trim(),
            CreatedAt = UtcNow
        };

        // The audit item includes the database-generated incident id.
        await using var transaction = await _db.Database.BeginTransactionAsync();
        _db.Incidents.Add(incident);
        await _db.SaveChangesAsync();

        _audit.Add(AuditAction.IncidentCreated, nameof(Incident), incident.Id, $"Incident #{incident.Id}",
            $"{incident.Type} · {camera.Name}");
        await _db.SaveChangesAsync();

        var result = await GetByIdAsync(incident.Id);
        await transaction.CommitAsync();
        await _events.TryNotifyAsync(_logger, "IncidentCreated", n => n.IncidentCreatedAsync(departmentId, result));
        return result;
    }

    public async Task<IncidentDto> AcknowledgeAsync(int id)
    {
        var incident = await LoadForWriteAsync(id);

        if (incident.Status != IncidentStatus.Active)
            throw new ConflictException("Only active incidents can be acknowledged.");

        incident.Status = IncidentStatus.Acknowledged;
        incident.HandlerId = _user.UserId;

        return await SaveUpdateAsync(incident, AuditAction.IncidentAcknowledged);
    }

    public async Task<IncidentDto> CloseAsync(int id, string note)
    {
        if (string.IsNullOrWhiteSpace(note))
            throw new BadRequestException("A resolution note is required before closing this incident.");

        var incident = await LoadForWriteAsync(id);

        if (incident.Status == IncidentStatus.Closed)
            throw new ConflictException("This incident is already closed.");

        incident.Status = IncidentStatus.Closed;
        incident.ReportNote = incident.Note;
        incident.Note = note.Trim();
        incident.ClosedAt = UtcNow;
        incident.HandlerId ??= _user.UserId;

        return await SaveUpdateAsync(incident, AuditAction.IncidentClosed, incident.Note);
    }

    public async Task<IncidentDto> ReassignAsync(int id, int assigneeId)
    {
        var departmentId = DepartmentId;
        var incident = await LoadForWriteAsync(id);

        if (incident.Status == IncidentStatus.Closed)
            throw new ConflictException("Closed incidents cannot be reassigned.");
        if (incident.Status == IncidentStatus.Acknowledged && incident.HandlerId == assigneeId)
            throw new ConflictException("This person is already handling the incident.");

        var assignee = await _db.Users.FirstOrDefaultAsync(u => u.Id == assigneeId
            && u.DepartmentId == departmentId
            && u.Status == UserStatus.Active
            && (u.Role == UserRole.Manager || u.Role == UserRole.Agent))
            ?? throw new BadRequestException("Assignee must be an active member of your department.");

        incident.HandlerId = assignee.Id;
        incident.Status = IncidentStatus.Acknowledged;

        return await SaveUpdateAsync(incident, AuditAction.IncidentReassigned, $"Assigned to {assignee.FullName}");
    }

    private async Task<IncidentDto> SaveUpdateAsync(Incident incident, AuditAction action, string? details = null)
    {
        _audit.Add(action, nameof(Incident), incident.Id, $"Incident #{incident.Id}", details);
        await using var transaction = await _db.Database.BeginTransactionAsync();
        try
        {
            // EF commits the incident and its audit entry in the same transaction.
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException("Another operator updated this incident. Review its current status and try again.");
        }

        var result = await GetByIdAsync(incident.Id);
        result.ChangedById = _user.UserId;
        result.Change = action;
        await transaction.CommitAsync();
        await _events.TryNotifyAsync(_logger, "IncidentUpdated", n => n.IncidentUpdatedAsync(DepartmentId, result));
        return result;
    }
}
