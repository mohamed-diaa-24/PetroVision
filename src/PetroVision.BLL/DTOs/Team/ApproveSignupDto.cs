using PetroVision.DAL.Enums;

namespace PetroVision.BLL.DTOs;

public class ApproveSignupDto
{
    // Agents only; ignored for managers (they have every ability by role).
    public List<PermissionType> Permissions { get; set; } = new();
}
