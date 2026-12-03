using PetroVision.DAL.Enums;

namespace PetroVision.BLL.DTOs;

public class CameraValuesDto
{
    public string Name { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public string StreamUrl { get; set; } = string.Empty;
    public List<DetectionType> Models { get; set; } = new();
}
