using System.ComponentModel.DataAnnotations;

namespace PetroVision.BLL.DTOs;

public class TestConnectionDto
{
    [Required, StringLength(500)]
    public string StreamUrl { get; set; } = string.Empty;
}
