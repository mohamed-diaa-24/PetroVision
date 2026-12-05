using PetroVision.DAL.Enums;

namespace PetroVision.BLL.DTOs;

// What the dashboard shows about a camera. Deliberately without StreamUrl / LiveStreamUrl:
// the RTSP address carries the camera's user name and password, and every agent sees the dashboard.
public class DashboardCameraDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public CameraHealth Health { get; set; }
    public bool IsMuted { get; set; }
    public DateTime? LastSeenAt { get; set; }
    public List<DetectionType> Models { get; set; } = new();   // enabled models only
}
