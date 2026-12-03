using PetroVision.DAL.Enums;

namespace PetroVision.BLL.DTOs;

public class AiModelConfigDto
{
    public DetectionType Type { get; set; }
    public bool IsEnabled { get; set; }
    public double ConfidenceThreshold { get; set; }
    public int CooldownMinutes { get; set; }
}
