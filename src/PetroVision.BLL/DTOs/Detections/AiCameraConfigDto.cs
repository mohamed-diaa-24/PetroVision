namespace PetroVision.BLL.DTOs;

// What the AI engine needs to know about its camera (GET /api/Detections/config/{cameraId}).
public class AiCameraConfigDto
{
    public int CameraId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string StreamUrl { get; set; } = string.Empty;
    public bool IsMuted { get; set; }
    public List<AiModelConfigDto> Models { get; set; } = new();
}
