using PetroVision.BLL.Validation;
using PetroVision.DAL.Enums;

namespace PetroVision.BLL.DTOs;

public class UpdatePermissionsDto
{
    [KnownPermissions]
    public List<PermissionType> Permissions { get; set; } = new();
}
