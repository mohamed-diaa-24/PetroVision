using System.ComponentModel.DataAnnotations;

namespace PetroVision.BLL.DTOs;

public class RejectRequestDto
{
    [Required, StringLength(500, MinimumLength = 3)]
    public string Reason { get; set; } = string.Empty;
}
