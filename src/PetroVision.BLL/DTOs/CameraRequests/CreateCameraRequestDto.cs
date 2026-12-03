using System.ComponentModel.DataAnnotations;
using PetroVision.DAL.Enums;

namespace PetroVision.BLL.DTOs;

public class CreateCameraRequestDto
{
    [EnumDataType(typeof(CameraRequestType))]
    public CameraRequestType Type { get; set; } = CameraRequestType.Add;

    // Required for Edit and Remove
    public int? CameraId { get; set; }

    // Add: Name and Location are required. Edit: empty = keep the current value.
    [StringLength(50)]
    public string? Name { get; set; }

    [StringLength(100)]
    public string? Location { get; set; }

    [StringLength(500)]
    public string? StreamUrl { get; set; }

    // Add: models to enable. Edit: null = keep current models.
    public List<DetectionType>? Models { get; set; }

    [StringLength(500)]
    public string? Reason { get; set; }
}
