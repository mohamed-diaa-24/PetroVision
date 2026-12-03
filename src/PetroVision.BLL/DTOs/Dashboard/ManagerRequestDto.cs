using PetroVision.DAL.Enums;

namespace PetroVision.BLL.DTOs;

// Owner: all departments
public class ManagerRequestDto
{
    public int UserId { get; set; }
    public string Applicant { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;
    public UserStatus Status { get; set; }
}
