using System.ComponentModel.DataAnnotations;
using PetroVision.DAL.Enums;

namespace PetroVision.BLL.Validation;

// A permission list may only hold permissions that exist. JSON accepts any number for an enum,
// so without this a request with 99 stored a permission nobody can see or remove in the app.
[AttributeUsage(AttributeTargets.Property)]
public sealed class KnownPermissionsAttribute : ValidationAttribute
{
    public KnownPermissionsAttribute() : base("Unknown permission: {0}.") { }

    protected override ValidationResult? IsValid(object? value, ValidationContext context)
    {
        if (value is not IEnumerable<PermissionType> permissions) return ValidationResult.Success;

        var unknown = permissions.Where(p => !Enum.IsDefined(p)).Select(p => ((int)p).ToString()).Distinct().ToList();
        return unknown.Count == 0
            ? ValidationResult.Success
            : new ValidationResult(FormatErrorMessage(string.Join(", ", unknown)), [context.MemberName ?? "Permissions"]);
    }
}
