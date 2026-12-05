namespace PetroVision.BLL.DTOs;

public enum DetectionOutcome
{
    AlertCreated,
    IncidentCreated,
    IgnoredModelDisabled,
    IgnoredLowConfidence,
    IgnoredDuplicate,
    IgnoredMuted          // PPE while the camera is muted
}
