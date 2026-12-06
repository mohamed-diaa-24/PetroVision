using PetroVision.DAL.Enums;

namespace PetroVision.BLL.DTOs;

public class SignupRequestItemDto
{
    public int UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string EmployeeCode { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public UserRole Role { get; set; }
    public int? DepartmentId { get; set; }
    public string? Department { get; set; }
    public DateTime AppliedAt { get; set; }
    public int Attempt { get; set; }        // 2 = sent again after one rejection
    public int MaxAttempts { get; set; }
}
