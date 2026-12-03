using System.ComponentModel.DataAnnotations;
using PetroVision.DAL.Enums;

namespace PetroVision.BLL.DTOs;

public class CreateIncidentDto
{
    [Range(1, int.MaxValue)]
    public int CameraId { get; set; }

    [EnumDataType(typeof(IncidentType))]
    public IncidentType Type { get; set; }

    [StringLength(1000)]
    public string? Note { get; set; }
}
