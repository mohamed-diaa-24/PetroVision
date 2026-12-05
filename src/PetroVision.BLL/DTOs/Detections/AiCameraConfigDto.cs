namespace PetroVision.BLL.DTOs;

// What the AI engine needs to know about a camera (GET /api/Detections/cameras, or config/{cameraId}).
public class AiCameraConfigDto
{
    public int CameraId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string StreamUrl { get; set; } = string.Empty;
    // PPE alerts are paused (the backend ignores PPE detections until MutedUntil). Keep running every model:
    // fire, smoke and fall detections are never paused.
    public bool IsMuted { get; set; }
    public DateTime? MutedUntil { get; set; }
    public List<AiModelConfigDto> Models { get; set; } = new();
}
