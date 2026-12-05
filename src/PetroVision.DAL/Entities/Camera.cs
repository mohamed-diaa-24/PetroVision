using PetroVision.DAL.Enums;

namespace PetroVision.DAL.Entities;

public class Camera
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public string StreamUrl { get; set; } = string.Empty;
    public CameraHealth Health { get; set; } = CameraHealth.Offline;
    // Mute pauses PPE alerts only, always for a limited time (see PetroVision.BLL/Rules/MuteRules.cs).
    // Fire, smoke and falls are never paused. Null = not muted.
    public DateTime? MutedUntil { get; set; }
    public string? MuteReason { get; set; }

    // URL of the AI engine's annotated live stream for this camera (MJPEG, e.g.
    // http://ai-ppe:8000/api/v1/stream/video). Internal address: browsers reach it only through
    // GET /api/Cameras/{id}/live, which checks the user's department.
    public string? LiveStreamUrl { get; set; }

    // Processing speed reported by the AI engine in its heartbeat.
    public double? LastFps { get; set; }

    // Soft delete: a removed camera keeps its alerts/incidents history.
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public DateTime? LastSeenAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public int DepartmentId { get; set; }
    public Department Department { get; set; } = null!;

    public ICollection<CameraModelConfig> ModelConfigs { get; set; } = new List<CameraModelConfig>();
}
