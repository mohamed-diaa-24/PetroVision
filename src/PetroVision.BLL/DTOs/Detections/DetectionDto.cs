using System.ComponentModel.DataAnnotations;
using PetroVision.DAL.Enums;

namespace PetroVision.BLL.DTOs;

// Sent by the AI service
public class DetectionDto
{
    [Range(1, int.MaxValue)]
    public int CameraId { get; set; }

    [EnumDataType(typeof(DetectionType))]
    public DetectionType Type { get; set; }

    [Range(0, 1)]
    public double Confidence { get; set; }

    [StringLength(500)]
    public string? EvidenceUrl { get; set; }

    [StringLength(250)]
    public string? Reason { get; set; }

    // Optional: the AI tracker's id for the worker (PPE). With it, the cooldown is per worker,
    // so two different workers on the same camera both raise an alert.
    [Range(0, int.MaxValue)]
    public int? TrackId { get; set; }
}
