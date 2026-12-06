using System.ComponentModel.DataAnnotations;
using PetroVision.BLL.Validation;
using PetroVision.DAL.Enums;

namespace PetroVision.BLL.DTOs;

// Management Team > Permissions: the rows the manager changed, saved together or not at all.
public class UpdateTeamPermissionsDto
{
    [Required, MinLength(1), MaxLength(200)]
    public List<AgentPermissionsDto> Agents { get; set; } = new();
}

public class AgentPermissionsDto
{
    [Range(1, int.MaxValue)]
    public int AgentId { get; set; }

    [KnownPermissions]
    public List<PermissionType> Permissions { get; set; } = new();
}
