using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PetroVision.BLL.Interfaces;
using PetroVision.DAL.Context;
using PetroVision.DAL.Enums;

namespace PetroVision.BLL.Services;

// A camera is Online only while the AI engine keeps reporting it (heartbeat every ~10 s, or a detection).
// If the engine crashes or loses the network it stops reporting, and nothing else would ever set the camera
// Offline: the dashboard would keep showing a healthy camera that nobody is watching.
public class CameraHealthService : ICameraHealthService
{
    private readonly PetroVisionDbContext _db;
    private readonly IEventNotifier _events;
    private readonly ILogger<CameraHealthService> _logger;
    private readonly TimeProvider _time;

    public CameraHealthService(PetroVisionDbContext db, IEventNotifier events, ILogger<CameraHealthService> logger,
        TimeProvider time)
    {
        _db = db;
        _events = events;
        _logger = logger;
        _time = time;
    }

    public async Task<int> MarkSilentCamerasOfflineAsync(TimeSpan offlineAfter, CancellationToken ct = default)
    {
        var lastAcceptable = _time.GetUtcNow().UtcDateTime - offlineAfter;

        var silent = await _db.Cameras
            .Where(c => !c.IsDeleted && c.Health == CameraHealth.Online
                        && (c.LastSeenAt == null || c.LastSeenAt < lastAcceptable))
            .ToListAsync(ct);

        if (silent.Count == 0) return 0;

        foreach (var camera in silent)
        {
            camera.Health = CameraHealth.Offline;
            camera.LastFps = null;
        }

        await _db.SaveChangesAsync(ct);

        foreach (var camera in silent)
        {
            _logger.LogWarning("Camera {CameraId} ({Name}) marked offline: no report since {LastSeenAt:u}",
                camera.Id, camera.Name, camera.LastSeenAt);
            await _events.TryNotifyAsync(_logger, "CameraStatusChanged",
                n => n.CameraStatusChangedAsync(camera.DepartmentId, camera.Id, camera.Health, camera.LastSeenAt));
        }

        return silent.Count;
    }
}
