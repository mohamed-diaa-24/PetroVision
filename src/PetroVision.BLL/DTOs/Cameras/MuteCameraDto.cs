using System.ComponentModel.DataAnnotations;
using PetroVision.BLL.Rules;

namespace PetroVision.BLL.DTOs;

// Mute: { "isMuted": true, "durationMinutes": 60, "reason": "Scaffolding work at gate A" }
// Unmute: { "isMuted": false }
public class MuteCameraDto : IValidatableObject
{
    public bool IsMuted { get; set; }

    // Required when muting: 15 minutes to 12 hours.
    public int? DurationMinutes { get; set; }

    // Required when muting.
    public string? Reason { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!IsMuted) yield break;

        if (DurationMinutes is null or < MuteRules.MinMinutes or > MuteRules.MaxMinutes)
            yield return new ValidationResult(
                $"Choose how long to mute: {MuteRules.MinMinutes} minutes to {MuteRules.MaxMinutes / 60} hours.",
                [nameof(DurationMinutes)]);

        var reason = Reason?.Trim() ?? string.Empty;
        if (reason.Length < MuteRules.ReasonMinLength || reason.Length > MuteRules.ReasonMaxLength)
            yield return new ValidationResult(
                $"Give a reason ({MuteRules.ReasonMinLength}-{MuteRules.ReasonMaxLength} characters): it is kept in the activity log.",
                [nameof(Reason)]);
    }
}
