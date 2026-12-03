using PetroVision.DAL.Enums;

namespace PetroVision.BLL.DTOs;

public class UpdatePermissionsDto
{
    public List<PermissionType> Permissions { get; set; } = new();
}
