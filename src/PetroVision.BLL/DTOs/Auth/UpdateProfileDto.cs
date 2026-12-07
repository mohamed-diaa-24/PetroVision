using System.ComponentModel.DataAnnotations;

namespace PetroVision.BLL.DTOs;

public class UpdateProfileDto
{
    [Required, StringLength(100, MinimumLength = 3)]
    public string FullName { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(150)]
    public string Email { get; set; } = string.Empty;

    public string? CurrentPassword { get; set; }
}
