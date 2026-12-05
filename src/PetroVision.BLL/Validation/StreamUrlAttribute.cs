using System.ComponentModel.DataAnnotations;
using PetroVision.BLL.Rules;

namespace PetroVision.BLL.Validation;

// A camera stream source (see StreamUrlRules). Empty passes: add [Required] where the URL is mandatory.
[AttributeUsage(AttributeTargets.Property)]
public sealed class StreamUrlAttribute : ValidationAttribute
{
    protected override ValidationResult? IsValid(object? value, ValidationContext context)
    {
        if (value is not string url || string.IsNullOrWhiteSpace(url)) return ValidationResult.Success;

        var problem = StreamUrlRules.Problem(url);
        return problem is null
            ? ValidationResult.Success
            : new ValidationResult(problem, context.MemberName is null ? null : [context.MemberName]);
    }
}
