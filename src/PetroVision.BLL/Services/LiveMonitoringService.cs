using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PetroVision.BLL.DTOs;
using PetroVision.BLL.Exceptions;
using PetroVision.BLL.Interfaces;
using PetroVision.BLL.Mapping;
using PetroVision.BLL.Rules;
using PetroVision.BLL.Settings;
using PetroVision.DAL.Context;
using PetroVision.DAL.Entities;
using PetroVision.DAL.Enums;

namespace PetroVision.BLL.Services;

// The live monitoring grid. Filtering, search, counting and paging run in the database, and only the page's
// cameras are loaded: a department with hundreds of cameras costs the same as one with nine.
public class LiveMonitoringService : ILiveMonitoringService
{
    private const int LatestEventsCount = 10;

    private readonly PetroVisionDbContext _db;
    private readonly ICurrentUser _user;
    private readonly AiEngineSettings _engine;
    private readonly TimeProvider _time;

    public LiveMonitoringService(PetroVisionDbContext db, ICurrentUser user, IOptions<AiEngineSettings> engine, TimeProvider time)
    {
        _db = db;
        _user = user;
        _engine = engine.Value;
        _time = time;
    }

    private DateTime UtcNow => _time.GetUtcNow().UtcDateTime;

    private IQueryable<Camera> Scoped()
    {
        var departmentId = _user.DepartmentId
            ?? throw new ForbiddenException("Your account is not assigned to a department yet.");
        return _db.Cameras.AsNoTracking().Where(c => c.DepartmentId == departmentId && !c.IsDeleted);
    }

    public async Task<LiveCameraPageDto> GetPageAsync(LiveCameraQueryDto query)
    {
        var cameras = Scoped();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            // LIKE with the user's %, _ and \ taken literally; case-insensitive on SQL Server and SQLite.
            var pattern = "%" + EscapeLike(query.Search.Trim()) + "%";
            cameras = cameras.Where(c => EF.Functions.Like(c.Name, pattern, "\\") || EF.Functions.Like(c.Location, pattern, "\\"));
        }

        var warning = cameras.Where(c => _db.Alerts.Any(a => a.CameraId == c.Id && a.Status == AlertStatus.New));
        var incident = cameras.Where(c => _db.Incidents.Any(i => i.CameraId == c.Id && i.Status != IncidentStatus.Closed));
        var offline = cameras.Where(c => c.Health == CameraHealth.Offline);

        var counts = new LiveCameraCountsDto
        {
            All = await cameras.CountAsync(),
            Warning = await warning.CountAsync(),
            Incident = await incident.CountAsync(),
            Offline = await offline.CountAsync()
        };

        var (filtered, total) = query.Filter switch
        {
            LiveCameraFilter.Warning => (warning, counts.Warning),
            LiveCameraFilter.Incident => (incident, counts.Incident),
            LiveCameraFilter.Offline => (offline, counts.Offline),
            _ => (cameras, counts.All)
        };

        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)query.PageSize));
        var page = Math.Min(query.Page, totalPages);    // a page that no longer exists (cameras removed) shows the last one

        // Stable order, so tiles do not jump around while people watch them.
        var pageCameras = await filtered
            .Include(c => c.ModelConfigs)
            .OrderBy(c => c.Name).ThenBy(c => c.Id)
            .Skip((page - 1) * query.PageSize)
            .Take(query.PageSize)
            .ToListAsync();

        return new LiveCameraPageDto
        {
            Items = await ToLiveAsync(pageCameras),
            Page = page,
            PageSize = query.PageSize,
            TotalItems = total,
            TotalPages = totalPages,
            Counts = counts
        };
    }

    public async Task<CameraOverviewDto> GetOverviewAsync(int cameraId)
    {
        var camera = await Scoped().Include(c => c.ModelConfigs).FirstOrDefaultAsync(c => c.Id == cameraId)
            ?? throw new NotFoundException("Camera not found.");

        var alerts = await _db.Alerts.AsNoTracking().Include(a => a.Camera)
            .Where(a => a.CameraId == cameraId)
            .OrderByDescending(a => a.CreatedAt).Take(LatestEventsCount)
            .ToListAsync();
        var incidents = await _db.Incidents.AsNoTracking().Include(i => i.Camera)
            .Where(i => i.CameraId == cameraId)
            .OrderByDescending(i => i.CreatedAt).Take(LatestEventsCount)
            .ToListAsync();

        return new CameraOverviewDto
        {
            Camera = (await ToLiveAsync([camera]))[0],
            LatestEvents = alerts.Select(EventMapping.ToEvent)
                .Concat(incidents.Select(EventMapping.ToEvent))
                .OrderByDescending(e => e.Time)
                .Take(LatestEventsCount)
                .ToList()
        };
    }

    public async Task EnsureVisibleAsync(int cameraId)
    {
        if (!await Scoped().AnyAsync(c => c.Id == cameraId))
            throw new NotFoundException("Camera not found.");
    }

    // Two queries for the whole page (open alerts per camera, open incidents), not two per camera.
    private async Task<List<LiveCameraDto>> ToLiveAsync(List<Camera> cameras)
    {
        var ids = cameras.Select(c => c.Id).ToList();
        var openAlerts = await _db.Alerts
            .Where(a => ids.Contains(a.CameraId) && a.Status == AlertStatus.New)
            .GroupBy(a => a.CameraId)
            .Select(g => new { CameraId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.CameraId, x => x.Count);
        var openIncidents = await _db.Incidents.AsNoTracking()
            .Include(i => i.Camera)
            .Where(i => ids.Contains(i.CameraId) && i.Status != IncidentStatus.Closed)
            .ToListAsync();

        var now = UtcNow;
        return cameras.Select(c => new LiveCameraDto
        {
            Id = c.Id,
            Name = c.Name,
            Location = c.Location,
            Health = c.Health,
            LastSeenAt = c.LastSeenAt,
            LastFps = c.LastFps,
            IsMuted = c.IsMuted(now),
            MutedUntil = c.IsMuted(now) ? c.MutedUntil : null,
            Models = c.ModelConfigs.Where(m => m.IsEnabled).Select(m => m.Type).OrderBy(t => t).ToList(),
            OpenAlerts = openAlerts.GetValueOrDefault(c.Id),
            ActiveIncident = openIncidents.Where(i => i.CameraId == c.Id)
                .OrderByDescending(i => i.CreatedAt).FirstOrDefault()?.ToEvent(),
            HasLiveView = _engine.IsConfigured || !string.IsNullOrWhiteSpace(c.LiveStreamUrl)
        }).ToList();
    }

    private static string EscapeLike(string text)
        => text.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}
