namespace PetroVision.BLL.DTOs;

public class UserDto
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string EmployeeCode { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public int? DepartmentId { get; set; }
    public string? DepartmentName { get; set; }
    public bool MustChangePassword { get; set; }
    public Guid? ProfilePhotoVersion { get; set; }
    public List<string> Permissions { get; set; } = new();
}
