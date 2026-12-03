using System.ComponentModel.DataAnnotations;

namespace PetroVision.BLL.DTOs;

public class ResetPasswordDto
{
    [Required, StringLength(150)]
    public string Identifier { get; set; } = string.Empty;

    [Required, RegularExpression(@"^\d{6}$", ErrorMessage = "The code is 6 digits.")]
    public string Code { get; set; } = string.Empty;

    [Required, MinLength(8)]
    public string NewPassword { get; set; } = string.Empty;
}
