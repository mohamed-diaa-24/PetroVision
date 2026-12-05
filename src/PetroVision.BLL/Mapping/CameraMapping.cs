using PetroVision.BLL.DTOs;
using PetroVision.BLL.Security;
using PetroVision.DAL.Entities;

namespace PetroVision.BLL.Mapping;

public static class CameraMapping
{
    // Safe by default: addresses are redacted unless the caller says this user manages cameras.
    // The live stream URL is an internal address (browsers use GET /api/Cameras/{id}/live), shown only to them.
    public static CameraDto ToDto(this Camera c, bool includeSecrets = false) => new()
    {
        Id = c.Id,
        Name = c.Name,
        Location = c.Location,
        StreamUrl = includeSecrets ? c.StreamUrl : StreamUrlRedactor.Redact(c.StreamUrl),
        Health = c.Health,
        IsMuted = c.IsMuted,
        LastSeenAt = c.LastSeenAt,
        LiveStreamUrl = includeSecrets ? c.LiveStreamUrl : null,
        HasLiveStream = !string.IsNullOrEmpty(c.LiveStreamUrl),
        LastFps = c.LastFps,
        Models = c.ModelConfigs
            .OrderBy(m => m.Type)
            .Select(m => new CameraModelDto
            {
                Type = m.Type,
                IsEnabled = m.IsEnabled,
                ConfidenceThreshold = m.ConfidenceThreshold,
                CooldownMinutes = m.CooldownMinutes,
                EvidenceRetentionDays = m.EvidenceRetentionDays
            })
            .ToList()
    };
}
