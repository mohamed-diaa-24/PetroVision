using PetroVision.DAL.Enums;

namespace PetroVision.BLL.DTOs;

public class OwnerIncidentDto
{
    public int Id { get; set; }
    public IncidentType Type { get; set; }
    public string Camera { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;
    public IncidentStatus Status { get; set; }
    public DateTime Time { get; set; }
}
