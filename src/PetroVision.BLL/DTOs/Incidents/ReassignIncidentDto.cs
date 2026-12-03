using System.ComponentModel.DataAnnotations;

namespace PetroVision.BLL.DTOs;

public class ReassignIncidentDto
{
    [Range(1, int.MaxValue)]
    public int AssigneeId { get; set; }
}
