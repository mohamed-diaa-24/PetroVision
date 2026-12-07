using System.ComponentModel.DataAnnotations;
using PetroVision.BLL.Validation;
using PetroVision.DAL.Enums;

namespace PetroVision.BLL.DTOs;

public class ApproveSignupDto
{
    public UserRole? Role { get; set; }

    [Range(1, int.MaxValue)]
    public int? DepartmentId { get; set; }

    // Optional permissions apply to Safety Agents.
    [KnownPermissions]
    public List<PermissionType> Permissions { get; set; } = new();
}
