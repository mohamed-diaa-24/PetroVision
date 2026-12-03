using System.ComponentModel.DataAnnotations;

namespace PetroVision.BLL.DTOs;

public class LoginRequestDto
{
    // Employee ID (e.g. "4710") or email address.
    [Required, StringLength(150)]
    public string Identifier { get; set; } = string.Empty;

    [Required]
    public string Password { get; set; } = string.Empty;
}
