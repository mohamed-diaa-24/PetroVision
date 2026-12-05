using Microsoft.EntityFrameworkCore;
using PetroVision.BLL.DTOs;
using PetroVision.BLL.Exceptions;
using PetroVision.BLL.Interfaces;
using PetroVision.BLL.Rules;
using PetroVision.DAL.Context;
using PetroVision.DAL.Entities;
using PetroVision.DAL.Enums;

namespace PetroVision.BLL.Services;

public class DashboardService : IDashboardService
{
    private const int LatestCount = 10;

    private readonly PetroVisionDbContext _db;
    private readonly ICurrentUser _user;
    private readonly TimeProvider _time;

    public DashboardService(PetroVisionDbContext db, ICurrentUser user, TimeProvider time)
    {
        _db = db;
        _user = user;
        _time = time;
    }

    // ---------- Manager / Agent ----------
    public async Task<DashboardDto> GetOperationsAsync()
    {
        var departmentId = _user.DepartmentId
            ?? throw new ForbiddenException("Your account is not assigned to a department yet.");

        var department = await _db.Departments.AsNoTracking()
            .FirstOrDefaultAsync(d => d.Id == departmentId)
            ?? throw new NotFoundException("Department not found.");

        var now = _time.GetUtcNow().UtcDateTime;
        var cameras = await _db.Cameras
            .AsNoTracking()
            .Include(c => c.ModelConfigs)
            .Where(c => c.DepartmentId == departmentId && !c.IsDeleted)
            .OrderBy(c => c.Name)
            .ToListAsync();

        var activeAlertLevels = await _db.Alerts
            .Where(a => a.Status == AlertStatus.New && a.Camera.DepartmentId == departmentId)
            .GroupBy(a => a.Level)
            .Select(g => new { Level = g.Key, Count = g.Count() })
            .ToListAsync();
        int CountOf(AlertLevel level) => activeAlertLevels.FirstOrDefault(x => x.Level == level)?.Count ?? 0;

        var openIncidents = await _db.Incidents
            .CountAsync(i => i.Status != IncidentStatus.Closed && i.Camera.DepartmentId == departmentId);

        var activeIncident = await _db.Incidents
            .AsNoTracking()
            .Include(i => i.Camera)
            .Where(i => i.Status == IncidentStatus.Active && i.Camera.DepartmentId == departmentId)
            .OrderByDescending(i => i.CreatedAt)
            .FirstOrDefaultAsync();

        // A model "runs" when it is enabled on a camera the AI engine is currently reporting.
        var modelTypes = cameras
            .Where(c => c.Health == CameraHealth.Online)
            .SelectMany(c => c.ModelConfigs)
            .Where(m => m.IsEnabled)
            .Select(m => m.Type)
            .Distinct()
            .OrderBy(t => t)
            .ToList();

        var setup = new DashboardSetupDto
        {
            CamerasAdded = cameras.Count,
            CamerasWithModels = cameras.Count(c => c.ModelConfigs.Any(m => m.IsEnabled))
        };

        return new DashboardDto
        {
            DepartmentName = department.Name,
            Setup = setup,
            NeedsSetup = !setup.IsComplete,
            ActiveAlerts = activeAlertLevels.Sum(x => x.Count),
            ActiveAlertsByLevel = new AlertLevelCountsDto
            {
                Low = CountOf(AlertLevel.Low),
                Medium = CountOf(AlertLevel.Medium),
                High = CountOf(AlertLevel.High)
            },
            OpenIncidents = openIncidents,
            ActiveIncident = activeIncident is null ? null : ToEvent(activeIncident),
            CamerasOnline = cameras.Count(c => c.Health == CameraHealth.Online),
            CamerasTotal = cameras.Count,
            ModelsRunning = modelTypes.Count,
            ModelTypes = modelTypes,
            LatestEvents = await LatestEventsAsync(departmentId),
            Cameras = cameras.Select(c => new DashboardCameraDto
            {
                Id = c.Id,
                Name = c.Name,
                Location = c.Location,
                Health = c.Health,
                IsMuted = c.IsMuted(now),
                MutedUntil = c.IsMuted(now) ? c.MutedUntil : null,
                MuteReason = c.IsMuted(now) ? c.MuteReason : null,
                LastSeenAt = c.LastSeenAt,
                Models = c.ModelConfigs.Where(m => m.IsEnabled).Select(m => m.Type).OrderBy(t => t).ToList()
            }).ToList(),
            Attention = _user.Role == nameof(UserRole.Manager) ? await AttentionAsync(departmentId) : null
        };
    }

    private async Task<List<EventDto>> LatestEventsAsync(int departmentId)
    {
        var alerts = await _db.Alerts
            .AsNoTracking()
            .Include(a => a.Camera)
            .Where(a => a.Camera.DepartmentId == departmentId)
            .OrderByDescending(a => a.CreatedAt)
            .Take(LatestCount)
            .ToListAsync();

        var incidents = await _db.Incidents
            .AsNoTracking()
            .Include(i => i.Camera)
            .Where(i => i.Camera.DepartmentId == departmentId)
            .OrderByDescending(i => i.CreatedAt)
            .Take(LatestCount)
            .ToListAsync();

        return alerts.Select(ToEvent)
            .Concat(incidents.Select(ToEvent))
            .OrderByDescending(e => e.Time)
            .Take(LatestCount)
            .ToList();
    }

    // Requests waiting for this manager: agents' sign-ups (same rule as SignupReviewService) and camera requests.
    private async Task<DashboardAttentionDto> AttentionAsync(int departmentId)
    {
        var pendingSignups = await _db.Users.CountAsync(u =>
            u.Status == UserStatus.Pending && u.Role == UserRole.Agent && u.DepartmentId == departmentId);

        var cameraRequests = await _db.CameraRequests
            .AsNoTracking()
            .Where(r => r.DepartmentId == departmentId && r.Status == RequestStatus.Pending)
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => r.RequestedBy.FullName)
            .ToListAsync();

        return new DashboardAttentionDto
        {
            PendingSignups = pendingSignups,
            PendingCameraRequests = cameraRequests.Count,
            CameraRequesters = cameraRequests.Distinct().Take(3).ToList()
        };
    }

    private static EventDto ToEvent(Alert a) => new()
    {
        Id = a.Id,
        Kind = "Alert",
        Title = a.Type switch
        {
            DetectionType.PPE => "PPE missing",
            DetectionType.Smoke => "Smoke detected",
            _ => $"{a.Type} alert"
        },
        Description = $"{a.Camera.Name} · {a.Camera.Location}",
        Level = a.Level.ToString().ToUpperInvariant(),
        Status = a.Status.ToString(),
        CameraId = a.CameraId,
        Time = a.CreatedAt
    };

    private static EventDto ToEvent(Incident i) => new()
    {
        Id = i.Id,
        Kind = "Incident",
        Title = i.Type == IncidentType.Other ? "Incident reported" : $"{i.Type} detected",
        Description = $"{i.Camera.Name} · {i.Camera.Location}",
        Level = "INCIDENT",
        Status = i.Status.ToString(),
        CameraId = i.CameraId,
        Time = i.CreatedAt
    };

    // ---------- Owner ----------
    public async Task<OwnerDashboardDto> GetOwnerAsync()
    {
        var pendingManagers = await _db.Users
            .AsNoTracking()
            .Include(u => u.Department)
            .Where(u => u.Role == UserRole.Manager && u.Status == UserStatus.Pending)
            .OrderBy(u => u.CreatedAt)
            .ToListAsync();

        var recentIncidents = await _db.Incidents
            .AsNoTracking()
            .Include(i => i.Camera).ThenInclude(c => c.Department)
            .OrderByDescending(i => i.CreatedAt)
            .Take(LatestCount)
            .ToListAsync();

        return new OwnerDashboardDto
        {
            Departments = await _db.Departments.CountAsync(),
            ManagersPending = pendingManagers.Count,
            PendingRequests = pendingManagers.Count,
            MajorIncidents = await _db.Incidents.CountAsync(),
            IncidentsRequiringAttention = await _db.Incidents.CountAsync(i => i.Status == IncidentStatus.Active),
            DevicesOnline = await _db.Cameras.CountAsync(c => !c.IsDeleted && c.Health == CameraHealth.Online),
            DevicesTotal = await _db.Cameras.CountAsync(c => !c.IsDeleted),
            ManagerRequests = pendingManagers.Select(u => new ManagerRequestDto
            {
                UserId = u.Id,
                Applicant = u.FullName,
                Department = u.Department?.Name ?? "—",
                Status = u.Status
            }).ToList(),
            RecentIncidents = recentIncidents.Select(i => new OwnerIncidentDto
            {
                Id = i.Id,
                Type = i.Type,
                Camera = i.Camera.Name,
                Department = i.Camera.Department.Name,
                Status = i.Status,
                Time = i.CreatedAt
            }).ToList()
        };
    }
}
