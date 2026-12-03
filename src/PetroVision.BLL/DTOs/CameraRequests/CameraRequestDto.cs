using PetroVision.DAL.Enums;

namespace PetroVision.BLL.DTOs;

public class CameraRequestDto
{
    public int Id { get; set; }
    public CameraRequestType Type { get; set; }
    public RequestStatus Status { get; set; }
    public int? CameraId { get; set; }
    public CameraValuesDto? Before { get; set; }   // current camera (Edit / Remove)
    public CameraValuesDto After { get; set; } = new();
    public string? Reason { get; set; }
    public int RequestedById { get; set; }
    public string RequestedBy { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public string? ReviewedBy { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public string? ReviewNote { get; set; }
}
