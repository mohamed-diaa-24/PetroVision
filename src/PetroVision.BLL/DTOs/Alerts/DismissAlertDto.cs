using System.ComponentModel.DataAnnotations;
using PetroVision.DAL.Enums;

namespace PetroVision.BLL.DTOs;

public class DismissAlertDto
{
    [EnumDataType(typeof(DismissReason))]
    public DismissReason Reason { get; set; }
}
