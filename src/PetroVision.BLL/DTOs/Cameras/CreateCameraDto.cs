using System.ComponentModel.DataAnnotations;
using PetroVision.BLL.Validation;

namespace PetroVision.BLL.DTOs;

public class CreateCameraDto
{
    [Required, StringLength(50)]
    public string Name { get; set; } = string.Empty;

    [Required, StringLength(100)]
    public string Location { get; set; } = string.Empty;

    // Where the camera streams from, e.g. rtsp://user:password@192.168.1.20:554/stream1
    [Required, StringLength(500), StreamUrl]
    public string StreamUrl { get; set; } = string.Empty;

    // Optional: the AI engine's live stream URL for this camera (http/https).
    [StringLength(500)]
    public string? LiveStreamUrl { get; set; }

    public List<CameraModelDto> Models { get; set; } = new();
}
