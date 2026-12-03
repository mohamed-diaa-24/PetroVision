using System.ComponentModel.DataAnnotations;

namespace PetroVision.BLL.DTOs;

public class ForgotPasswordDto
{
    // Employee ID or email
    [Required, StringLength(150)]
    public string Identifier { get; set; } = string.Empty;
}
