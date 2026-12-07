using System.ComponentModel.DataAnnotations;

namespace PetroVision.BLL.DTOs;

public sealed record ManagerDto(int Id, string FullName, string EmployeeCode, string Email,
    int? DepartmentId, string? Department, string Status, DateTime? LastActiveAt, bool NeedsPasswordSetup);

public sealed class SaveManagerDto
{
    [Required, StringLength(100, MinimumLength = 3)]
    public string FullName { get; set; } = string.Empty;

    [Required, StringLength(20), RegularExpression(@"^\s*[A-Za-z0-9][A-Za-z0-9._-]*\s*$")]
    public string EmployeeCode { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(150)]
    public string Email { get; set; } = string.Empty;

    [Range(1, int.MaxValue)]
    public int DepartmentId { get; set; }
}
