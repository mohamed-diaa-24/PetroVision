using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PetroVision.BLL.DTOs;
using PetroVision.BLL.Exceptions;
using PetroVision.BLL.Interfaces;
using PetroVision.BLL.Mapping;
using PetroVision.BLL.Rules;
using PetroVision.DAL.Context;
using PetroVision.DAL.Entities;
using PetroVision.DAL.Enums;

namespace PetroVision.BLL.Services;

public class DetectionService : IDetectionService
{
    // PPE detections at or above this confidence become MEDIUM alerts, otherwise LOW.
    private const double MediumLevelConfidence = 0.75;

    private readonly PetroVisionDbContext _db;
    private readonly IEventNotifier _events;
    private readonly ILogger<DetectionService> _logger;
    private readonly TimeProvider _time;

    private DateTime UtcNow => _time.GetUtcNow().UtcDateTime;

    public DetectionService(PetroVisionDbContext db, IEventNotifier events, ILogger<DetectionService> logger, TimeProvider time)
    {
        _db = db;
        _events = events;
        _logger = logger;
        _time = time;
    }

    public async Task<DetectionResultDto> ProcessAsync(DetectionDto dto)
    {
        var camera = await _db.Cameras
            .Include(c => c.ModelConfigs)
            .FirstOrDefaultAsync(c => c.Id == dto.CameraId && !c.IsDeleted)
            ?? throw new NotFoundException("Camera not found.");

        var previousHealth = camera.Health;
        var now = UtcNow;

        // Any detection proves the camera is alive.
        camera.Health = CameraHealth.Online;
        camera.LastSeenAt = now;

        var (result, alert, incident) = await ApplyAsync(camera, dto, now);

        // ---- real-time events (changes are saved at this point) ----
        if (previousHealth != camera.Health)
            await NotifyCameraStatusAsync(camera);

        if (alert is not null)
            await _events.TryNotifyAsync(_logger, "AlertCreated",
                n => n.AlertCreatedAsync(camera.DepartmentId, alert.ToDto()));

        if (incident is not null)
            await _events.TryNotifyAsync(_logger, "IncidentCreated", async n =>
            {
                var created = await _db.Incidents.AsNoTracking().WithDetails().FirstAsync(i => i.Id == incident.Id);
                await n.IncidentCreatedAsync(camera.DepartmentId, created.ToDto());
            });

        return result;
    }

    // Applies the detection rules and saves. Returns the created alert or incident, if any.
    private async Task<(DetectionResultDto Result, Alert? Alert, Incident? Incident)> ApplyAsync(
        Camera camera, DetectionDto dto, DateTime now)
    {
        // 1) Model must be assigned to this camera and enabled
        var config = camera.ModelConfigs.FirstOrDefault(m => m.Type == dto.Type);
        if (config is null || !config.IsEnabled)
            return (await IgnoreAsync(DetectionOutcome.IgnoredModelDisabled), null, null);

        // 2) Confidence threshold
        if (dto.Confidence < config.ConfidenceThreshold)
            return (await IgnoreAsync(DetectionOutcome.IgnoredLowConfidence), null, null);

        // 2b) Muted camera: PPE alerts are paused. Fire, smoke and falls are never paused (MuteRules).
        if (camera.Pauses(dto.Type, now))
            return (await IgnoreAsync(DetectionOutcome.IgnoredMuted), null, null);

        // 3) PPE / Smoke -> Alert (smoke is an early fire warning: always High, a person decides whether to escalate)
        if (dto.Type is DetectionType.PPE or DetectionType.Smoke)
        {
            if (await IsAlertCoolingDownAsync(camera.Id, dto.Type, dto.TrackId, config.CooldownMinutes, now))
                return (await IgnoreAsync(DetectionOutcome.IgnoredDuplicate), null, null);

            var alert = new Alert
            {
                CameraId = camera.Id,
                Camera = camera,
                Type = dto.Type,
                Level = dto.Type == DetectionType.Smoke ? AlertLevel.High
                    : dto.Confidence >= MediumLevelConfidence ? AlertLevel.Medium : AlertLevel.Low,
                Status = AlertStatus.New,
                Reason = string.IsNullOrWhiteSpace(dto.Reason)
                    ? (dto.Type == DetectionType.Smoke ? "Smoke detected" : "Missing PPE")
                    : dto.Reason.Trim(),
                Confidence = dto.Confidence,
                EvidenceUrl = dto.EvidenceUrl,
                TrackId = dto.TrackId,
                CreatedAt = now
            };

            _db.Alerts.Add(alert);
            await _db.SaveChangesAsync();

            return (new DetectionResultDto { Outcome = DetectionOutcome.AlertCreated, Id = alert.Id }, alert, null);
        }

        // 4) Fall / Fire -> Incident
        var incidentType = dto.Type == DetectionType.Fall ? IncidentType.Fall : IncidentType.Fire;

        if (await IsIncidentDuplicateAsync(camera.Id, incidentType, config.CooldownMinutes, now))
            return (await IgnoreAsync(DetectionOutcome.IgnoredDuplicate), null, null);

        var incident = new Incident
        {
            CameraId = camera.Id,
            Type = incidentType,
            Status = IncidentStatus.Active,
            Confidence = dto.Confidence,
            EvidenceUrl = dto.EvidenceUrl,
            CreatedAt = now
        };

        _db.Incidents.Add(incident);
        await _db.SaveChangesAsync();

        return (new DetectionResultDto { Outcome = DetectionOutcome.IncidentCreated, Id = incident.Id }, null, incident);
    }

    public async Task HeartbeatAsync(HeartbeatDto dto)
    {
        var camera = await _db.Cameras.FirstOrDefaultAsync(c => c.Id == dto.CameraId && !c.IsDeleted)
            ?? throw new NotFoundException("Camera not found.");

        var previousHealth = camera.Health;
        camera.Health = dto.IsOnline ? CameraHealth.Online : CameraHealth.Offline;
        camera.LastFps = dto.IsOnline ? dto.Fps : null;
        if (dto.IsOnline) camera.LastSeenAt = UtcNow;

        await _db.SaveChangesAsync();

        // Only real transitions (e.g. Offline -> Online), not every heartbeat.
        if (previousHealth != camera.Health)
            await NotifyCameraStatusAsync(camera);
    }

    // Lets the AI engine skip models that are disabled for its camera (saves GPU/CPU) and use the
    // thresholds the manager set in the dashboard. The backend still applies them on every detection.
    public async Task<AiCameraConfigDto> GetCameraConfigAsync(int cameraId)
    {
        var camera = await _db.Cameras.AsNoTracking()
            .Include(c => c.ModelConfigs)
            .FirstOrDefaultAsync(c => c.Id == cameraId && !c.IsDeleted)
            ?? throw new NotFoundException("Camera not found.");

        return ToAiConfig(camera, UtcNow);
    }

    // Every camera of every department: the AI engine watches all of them, so adding a camera in the
    // dashboard is all it takes (no per-camera setting on the engine's side).
    public async Task<List<AiCameraConfigDto>> GetAllCameraConfigsAsync()
    {
        var cameras = await _db.Cameras.AsNoTracking()
            .Include(c => c.ModelConfigs)
            .Where(c => !c.IsDeleted)
            .OrderBy(c => c.Id)
            .ToListAsync();

        var now = UtcNow;
        return cameras.Select(c => ToAiConfig(c, now)).ToList();
    }

    private static AiCameraConfigDto ToAiConfig(Camera camera, DateTime now) => new()
    {
        CameraId = camera.Id,
        Name = camera.Name,
        StreamUrl = camera.StreamUrl,
        IsMuted = camera.IsMuted(now),
        MutedUntil = camera.IsMuted(now) ? camera.MutedUntil : null,
        Models = camera.ModelConfigs
            .OrderBy(m => m.Type)
            .Select(m => new AiModelConfigDto
            {
                Type = m.Type,
                IsEnabled = m.IsEnabled,
                ConfidenceThreshold = m.ConfidenceThreshold,
                CooldownMinutes = m.CooldownMinutes
            })
            .ToList()
    };

    private Task NotifyCameraStatusAsync(Camera camera)
        => _events.TryNotifyAsync(_logger, "CameraStatusChanged",
            n => n.CameraStatusChangedAsync(camera.DepartmentId, camera.Id, camera.Health, camera.LastSeenAt));

    private async Task<DetectionResultDto> IgnoreAsync(DetectionOutcome outcome)
    {
        await _db.SaveChangesAsync(); // keeps the camera heartbeat
        return new DetectionResultDto { Outcome = outcome };
    }

    // With a track id the cooldown is per worker (the AI already de-duplicates the same person);
    // without one it is per camera, as before.
    private Task<bool> IsAlertCoolingDownAsync(int cameraId, DetectionType type, int? trackId, int cooldownMinutes, DateTime now)
    {
        if (type == DetectionType.Smoke)
        {
            var dismissedCutoff = now.AddMinutes(-Math.Max(cooldownMinutes, 0));
            // Keep one warning pending review. An acknowledged warning allows the next confirmed report.
            return _db.Alerts.AnyAsync(a => a.CameraId == cameraId && a.Type == DetectionType.Smoke
                && (a.Status == AlertStatus.New || (cooldownMinutes > 0 && a.Status == AlertStatus.Dismissed
                    && (a.HandledAt ?? a.CreatedAt) >= dismissedCutoff)));
        }

        if (cooldownMinutes <= 0) return Task.FromResult(false);

        var cutoff = now.AddMinutes(-cooldownMinutes);
        var recent = _db.Alerts.Where(a => a.CameraId == cameraId && a.Type == type && a.CreatedAt >= cutoff);

        if (trackId.HasValue)
        {
            var id = trackId.Value;
            recent = recent.Where(a => a.TrackId == id);
        }

        return recent.AnyAsync();
    }

    // No new incident while one of the same type is still open on that camera, or inside the cooldown.
    private Task<bool> IsIncidentDuplicateAsync(int cameraId, IncidentType type, int cooldownMinutes, DateTime now)
    {
        var cutoff = now.AddMinutes(-Math.Max(cooldownMinutes, 0));

        return _db.Incidents.AnyAsync(i => i.CameraId == cameraId
                                           && i.Type == type
                                           && (i.Status != IncidentStatus.Closed || i.CreatedAt >= cutoff));
    }
}
