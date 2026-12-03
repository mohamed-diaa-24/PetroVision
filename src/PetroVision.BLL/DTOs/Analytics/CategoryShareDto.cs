using PetroVision.DAL.Enums;

namespace PetroVision.BLL.DTOs;

public class CategoryShareDto
{
    public DetectionType Type { get; set; }
    public int Count { get; set; }
    public double Percent { get; set; }
}
