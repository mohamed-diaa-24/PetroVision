using System.ComponentModel.DataAnnotations;
using PetroVision.DAL.Enums;

namespace PetroVision.BLL.DTOs;

public class CameraModelDto
{
    [EnumDataType(typeof(DetectionType))]
    public DetectionType Type { get; set; }
    public bool IsEnabled { get; set; } = true;

    [Range(0.1, 1)]
    public double ConfidenceThreshold { get; set; } = 0.70;

    [Range(0, 1440)]
    public int CooldownMinutes { get; set; } = 2;

    [Range(1, 365)]
    public int EvidenceRetentionDays { get; set; } = 30;
}
