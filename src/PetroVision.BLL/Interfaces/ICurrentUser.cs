using PetroVision.DAL.Enums;

namespace PetroVision.BLL.Interfaces;

public interface ICurrentUser
{
    int UserId { get; }
    string Role { get; }
    int? DepartmentId { get; }

    // Agent permissions from the token ("permission" claims). Managers have none: their role covers them.
    bool HasPermission(PermissionType permission);
}
