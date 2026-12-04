using System.ComponentModel.DataAnnotations;
using PetroVision.DAL.Enums;

namespace PetroVision.BLL.DTOs;

public class SignupRequestDto
{
    [Required, StringLength(100, MinimumLength = 3)]
    public string FullName { get; set; } = string.Empty;

    // Login treats any identifier containing '@' as an email, so a code with '@' could never sign in.
    [Required, StringLength(20)]
    [RegularExpression(@"^\s*[A-Za-z0-9][A-Za-z0-9._-]*\s*$",
        ErrorMessage = "Employee code may only contain letters, digits, '.', '_' and '-'.")]
    public string EmployeeCode { get; set; } = string.Empty;

    // 150 = the Users.Email column; longer values failed with a database error (500) instead of a 400.
    [Required, EmailAddress, StringLength(150)]
    public string Email { get; set; } = string.Empty;

    [Required, MinLength(8)]
    public string Password { get; set; } = string.Empty;

    // Agent requests are reviewed by the department manager, Manager requests by the owner.
    [EnumDataType(typeof(UserRole))]
    public UserRole Role { get; set; } = UserRole.Agent;

    [Range(1, int.MaxValue)]
    public int DepartmentId { get; set; }
}
