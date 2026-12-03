using System.ComponentModel.DataAnnotations;

namespace PetroVision.BLL.DTOs;

public class CloseIncidentDto
{
    [Required, StringLength(1000)]
    public string Note { get; set; } = string.Empty;
}
