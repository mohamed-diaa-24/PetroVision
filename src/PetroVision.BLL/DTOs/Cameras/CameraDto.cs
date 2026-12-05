using PetroVision.DAL.Enums;

namespace PetroVision.BLL.DTOs;

public class CameraDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public string StreamUrl { get; set; } = string.Empty;
    public CameraHealth Health { get; set; }
    public bool IsMuted { get; set; }          // PPE alerts paused right now (fire, smoke, falls never are)
    public DateTime? MutedUntil { get; set; }
    public string? MuteReason { get; set; }
    public DateTime? LastSeenAt { get; set; }
    public string? LiveStreamUrl { get; set; }
    public bool HasLiveStream { get; set; }     // the frontend shows GET /api/Cameras/{id}/live when true
    public double? LastFps { get; set; }
    public List<CameraModelDto> Models { get; set; } = new();
}
