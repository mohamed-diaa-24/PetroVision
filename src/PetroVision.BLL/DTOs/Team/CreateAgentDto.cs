using System.ComponentModel.DataAnnotations;
using PetroVision.BLL.Validation;
using PetroVision.DAL.Enums;

namespace PetroVision.BLL.DTOs;

public class CreateAgentDto
{
    [Required, StringLength(100, MinimumLength = 3)]
    public string FullName { get; set; } = string.Empty;

    [Required, StringLength(20)]
    public string EmployeeCode { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(150)]
    public string Email { get; set; } = string.Empty;

    [KnownPermissions]
    public List<PermissionType> Permissions { get; set; } = new();
}
