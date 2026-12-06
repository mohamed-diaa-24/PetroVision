using System.ComponentModel.DataAnnotations;
using PetroVision.DAL.Enums;

namespace PetroVision.BLL.DTOs;

public sealed class AlertQueryDto : IValidatableObject
{
    [Range(1, int.MaxValue)]
    public int Page { get; set; } = 1;
    [Range(1, 50)]
    public int PageSize { get; set; } = 15;
    [Range(1, int.MaxValue)]
    public int? CameraId { get; set; }
    public AlertStatus? Status { get; set; }
    public AlertLevel? Level { get; set; }
    public DetectionType? Type { get; set; }
    public DateTimeOffset? From { get; set; }
    public DateTimeOffset? Before { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (From is { } from && Before is { } before && from >= before)
            yield return new ValidationResult("The end of the date range must follow its start.", [nameof(Before)]);
    }
}

public sealed record AlertPageDto(List<AlertDto> Items, int Page, int PageSize, int TotalItems, int TotalPages);
