using PetroVision.DAL.Enums;

namespace PetroVision.BLL.DTOs;

// One tile of the live monitoring grid: what the camera is, whether it streams, and what needs attention on it.
public class LiveCameraDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public CameraHealth Health { get; set; }
    public DateTime? LastSeenAt { get; set; }
    public double? LastFps { get; set; }
    public bool IsMuted { get; set; }                         // PPE alerts paused (fire, smoke, falls never are)
    public DateTime? MutedUntil { get; set; }
    public List<DetectionType> Models { get; set; } = new();  // enabled only
    public int OpenAlerts { get; set; }                       // alerts nobody has handled yet (New)
    public EventDto? ActiveIncident { get; set; }             // the latest incident not closed yet
    public bool HasLiveView { get; set; }                     // video and snapshots can be shown
}
