using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PetroVision.BLL.DTOs;
using PetroVision.BLL.Exceptions;
using PetroVision.BLL.Interfaces;
using PetroVision.BLL.Mapping;
using PetroVision.BLL.Rules;
using PetroVision.BLL.Security;
using PetroVision.DAL.Context;
using PetroVision.DAL.Entities;
using PetroVision.DAL.Enums;

namespace PetroVision.BLL.Services;

public class CameraService : ICameraService
{
    private readonly PetroVisionDbContext _db;
    private readonly ICurrentUser _user;
    private readonly IAuditLogger _audit;
    private readonly IEventNotifier _events;
    private readonly ILogger<CameraService> _logger;
    private readonly TimeProvider _time;

    private DateTime UtcNow => _time.GetUtcNow().UtcDateTime;

    public CameraService(PetroVisionDbContext db, ICurrentUser user, IAuditLogger audit,
        IEventNotifier events, ILogger<CameraService> logger, TimeProvider time)
    {
        _db = db;
        _user = user;
        _audit = audit;
        _events = events;
        _logger = logger;
        _time = time;
    }

    // Every query is limited to the current user's department and hides removed cameras.
    private IQueryable<Camera> Scoped()
    {
        var departmentId = _user.DepartmentId
            ?? throw new ForbiddenException("Your account is not assigned to a department yet.");

        return _db.Cameras.Where(c => c.DepartmentId == departmentId && !c.IsDeleted);
    }

    public async Task<List<CameraDto>> GetAllAsync()
    {
        var cameras = await Scoped()
            .AsNoTracking()
            .Include(c => c.ModelConfigs)
            .OrderBy(c => c.Name)
            .ToListAsync();

        return cameras.Select(c => c.ToDto(UtcNow, _user.CanManageCameras())).ToList();
    }

    public async Task<CameraDto> GetByIdAsync(int id)
    {
        var camera = await Scoped()
            .AsNoTracking()
            .Include(c => c.ModelConfigs)
            .FirstOrDefaultAsync(c => c.Id == id)
            ?? throw new NotFoundException("Camera not found.");

        return camera.ToDto(UtcNow, _user.CanManageCameras());
    }

    public async Task<CameraDto> CreateAsync(CreateCameraDto dto)
    {
        var departmentId = _user.DepartmentId
            ?? throw new ForbiddenException("Your account is not assigned to a department yet.");

        var models = PrepareModels(dto.Models);
        var name = dto.Name.Trim();

        if (await _db.Cameras.AnyAsync(c => c.DepartmentId == departmentId && !c.IsDeleted && c.Name == name))
            throw new ConflictException("A camera with this name already exists in your department.");

        var camera = new Camera
        {
            Name = name,
            Location = dto.Location.Trim(),
            StreamUrl = dto.StreamUrl.Trim(),
            LiveStreamUrl = NormalizeLiveStreamUrl(dto.LiveStreamUrl),
            DepartmentId = departmentId,
            Health = CameraHealth.Offline,
            ModelConfigs = models.Select(ToConfig).ToList(),
            CreatedAt = UtcNow
        };

        _db.Cameras.Add(camera);
        await _db.SaveChangesAsync();

        _audit.Add(AuditAction.CameraCreated, nameof(Camera), camera.Id, camera.Name, camera.Location);
        await _db.SaveChangesAsync();

        return await ChangedAsync(camera, CameraChangeActions.Created);
    }

    public async Task<CameraDto> UpdateAsync(int id, UpdateCameraDto dto)
    {
        var camera = await Scoped()
            .Include(c => c.ModelConfigs)
            .FirstOrDefaultAsync(c => c.Id == id)
            ?? throw new NotFoundException("Camera not found.");

        var name = dto.Name.Trim();
        var location = dto.Location.Trim();
        var streamUrl = dto.StreamUrl.Trim();
        var liveStreamUrl = NormalizeLiveStreamUrl(dto.LiveStreamUrl);

        if (await _db.Cameras.AnyAsync(c => c.Id != id && c.DepartmentId == camera.DepartmentId
                                            && !c.IsDeleted && c.Name == name))
            throw new ConflictException("A camera with this name already exists in your department.");

        var changes = new List<string>();
        if (camera.Name != name) changes.Add($"Name: {camera.Name} → {name}");
        if (camera.Location != location) changes.Add($"Location: {camera.Location} → {location}");
        if (camera.StreamUrl != streamUrl) changes.Add("Stream source changed");
        if (camera.LiveStreamUrl != liveStreamUrl) changes.Add(liveStreamUrl is null ? "Live view removed" : "Live view source changed");

        if (changes.Count == 0) return camera.ToDto(UtcNow, _user.CanManageCameras());

        camera.Name = name;
        camera.Location = location;
        camera.StreamUrl = streamUrl;
        camera.LiveStreamUrl = liveStreamUrl;

        _audit.Add(AuditAction.CameraUpdated, nameof(Camera), camera.Id, camera.Name, string.Join("; ", changes));
        await _db.SaveChangesAsync();

        return await ChangedAsync(camera, CameraChangeActions.Updated);
    }

    public async Task<CameraDto> UpdateModelsAsync(int id, List<CameraModelDto> models)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var camera = await Scoped()
            .Include(c => c.ModelConfigs)
            .FirstOrDefaultAsync(c => c.Id == id)
            ?? throw new NotFoundException("Camera not found.");

        var incoming = PrepareModels(models);

        var toRemove = camera.ModelConfigs
            .Where(existing => incoming.All(m => m.Type != existing.Type))
            .ToList();
        _db.CameraModelConfigs.RemoveRange(toRemove);

        foreach (var m in incoming)
        {
            var existing = camera.ModelConfigs.FirstOrDefault(e => e.Type == m.Type);

            if (existing is null)
            {
                camera.ModelConfigs.Add(ToConfig(m));
            }
            else
            {
                existing.IsEnabled = m.IsEnabled;
                existing.ConfidenceThreshold = m.ConfidenceThreshold;
                existing.CooldownMinutes = m.CooldownMinutes;
                existing.EvidenceRetentionDays = m.EvidenceRetentionDays;
            }
        }

        _audit.Add(AuditAction.CameraModelsUpdated, nameof(Camera), camera.Id, camera.Name,
            string.Join(", ", incoming.Select(m =>
                $"{m.Type} {(m.IsEnabled ? "on" : "off")} ≥{m.ConfidenceThreshold:0.00}")));
        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        return await ChangedAsync(camera, CameraChangeActions.Updated);
    }

    private static List<CameraModelDto> PrepareModels(List<CameraModelDto>? models)
    {
        models ??= [];
        if (models.Any(model => model is null || !Enum.IsDefined(model.Type)))
            throw new BadRequestException("Choose a supported detection model.");

        var effective = models.GroupBy(model => model.Type).Select(group => group.Last()).ToList();
        CameraModelRules.RequireEnabledModel(effective.Any(model => model.IsEnabled));
        return effective;
    }

    // See MuteRules: pauses PPE alerts only, for a limited time, with a reason. Fire, smoke and falls keep alerting.
    public async Task<CameraDto> SetMuteAsync(int id, MuteCameraDto dto)
    {
        var camera = await Scoped()
            .Include(c => c.ModelConfigs)
            .FirstOrDefaultAsync(c => c.Id == id)
            ?? throw new NotFoundException("Camera not found.");

        var now = UtcNow;

        if (!dto.IsMuted)
        {
            if (!camera.IsMuted(now)) return camera.ToDto(now, _user.CanManageCameras());   // already unmuted

            camera.MutedUntil = null;
            camera.MuteReason = null;
            _audit.Add(AuditAction.CameraUnmuted, nameof(Camera), camera.Id, camera.Name, "PPE alerts resumed");
            await _db.SaveChangesAsync();
            return await ChangedAsync(camera, CameraChangeActions.Updated);
        }

        // The DTO validation already checked these; repeated so the rule holds for every caller.
        var minutes = dto.DurationMinutes ?? 0;
        var reason = dto.Reason?.Trim() ?? string.Empty;
        if (minutes is < MuteRules.MinMinutes or > MuteRules.MaxMinutes)
            throw new BadRequestException($"A camera can be muted for {MuteRules.MinMinutes} minutes to {MuteRules.MaxMinutes / 60} hours.");
        if (reason.Length is < MuteRules.ReasonMinLength or > MuteRules.ReasonMaxLength)
            throw new BadRequestException("A reason is required to mute a camera.");

        if (!camera.ModelConfigs.Any(m => m.IsEnabled && MuteRules.PausableTypes.Contains(m.Type)))
            throw new BadRequestException(
                "Nothing to mute: PPE detection is off on this camera. Fire, smoke and fall detection cannot be muted.");

        camera.MutedUntil = now.AddMinutes(minutes);
        camera.MuteReason = reason;
        _audit.Add(AuditAction.CameraMuted, nameof(Camera), camera.Id, camera.Name,
            $"PPE alerts paused for {minutes} min, until {camera.MutedUntil:yyyy-MM-dd HH:mm} UTC. Reason: {reason}");
        await _db.SaveChangesAsync();

        return await ChangedAsync(camera, CameraChangeActions.Updated);
    }

    public async Task DeleteAsync(int id)
    {
        var camera = await Scoped().FirstOrDefaultAsync(c => c.Id == id)
            ?? throw new NotFoundException("Camera not found.");

        // Soft delete: alerts and incidents keep pointing at this camera for the audit trail.
        camera.IsDeleted = true;
        camera.DeletedAt = UtcNow;
        camera.Health = CameraHealth.Offline;
        _audit.Add(AuditAction.CameraDeleted, nameof(Camera), camera.Id, camera.Name);
        await _db.SaveChangesAsync();

        await _events.TryNotifyAsync(_logger, "CamerasChanged",
            n => n.CamerasChangedAsync(camera.DepartmentId, CameraChangeActions.Deleted, camera.Id, null));
    }

    // Only absolute http(s) URLs: the API itself opens this address (live view proxy).
    private static string? NormalizeLiveStreamUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;

        var trimmed = url.Trim();
        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            throw new BadRequestException("Live stream URL must be an absolute http or https URL.");

        return trimmed;
    }

    // Pushes CamerasChanged and returns the camera to the caller. The event goes to the whole department,
    // so it carries the redacted camera; the caller (allowed to manage cameras) gets the full one.
    private async Task<CameraDto> ChangedAsync(Camera camera, string action)
    {
        var shared = camera.ToDto(UtcNow);
        await _events.TryNotifyAsync(_logger, "CamerasChanged",
            n => n.CamerasChangedAsync(camera.DepartmentId, action, camera.Id, shared));
        return camera.ToDto(UtcNow, _user.CanManageCameras());
    }

    private static CameraModelConfig ToConfig(CameraModelDto m) => new()
    {
        Type = m.Type,
        IsEnabled = m.IsEnabled,
        ConfidenceThreshold = m.ConfidenceThreshold,
        CooldownMinutes = m.CooldownMinutes,
        EvidenceRetentionDays = m.EvidenceRetentionDays
    };
}
