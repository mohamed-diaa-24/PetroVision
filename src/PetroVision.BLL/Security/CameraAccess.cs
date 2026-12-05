using PetroVision.BLL.Interfaces;
using PetroVision.DAL.Enums;

namespace PetroVision.BLL.Security;

public static class CameraAccess
{
    // Same rule as the ManageCameras policy: managers, and agents given that permission.
    public static bool CanManageCameras(this ICurrentUser user)
        => user.Role == nameof(UserRole.Manager) || user.HasPermission(PermissionType.ManageCameras);
}
