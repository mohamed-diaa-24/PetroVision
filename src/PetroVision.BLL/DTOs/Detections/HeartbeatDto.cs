using System.ComponentModel.DataAnnotations;

namespace PetroVision.BLL.DTOs;

public class HeartbeatDto
{
    [Range(1, int.MaxValue)]
    public int CameraId { get; set; }

    public bool IsOnline { get; set; } = true;

    // Optional: frames per second the AI engine is processing for this camera.
    [Range(0, 1000)]
    public double? Fps { get; set; }
}
