using System.ComponentModel.DataAnnotations;

namespace PetroVision.BLL.DTOs;

public class UpdateCameraDto
{
    [Required, StringLength(50)]
    public string Name { get; set; } = string.Empty;

    [Required, StringLength(100)]
    public string Location { get; set; } = string.Empty;

    [StringLength(500)]
    public string StreamUrl { get; set; } = string.Empty;

    // Optional: the AI engine's live stream URL (http/https). Empty = no live view.
    [StringLength(500)]
    public string? LiveStreamUrl { get; set; }
}
