using PetroVision.DAL.Entities;
using PetroVision.DAL.Enums;

namespace PetroVision.BLL.Rules;

// What "mute" means, in one place.
//
// Muting a camera pauses its PPE alerts for a limited time, e.g. while a crew works in front of it with
// permitted equipment, or while it is being serviced. It is not a way to silence a camera:
// - Fire, smoke (early fire) and falls are life-safety events and are never paused.
// - A mute always ends by itself (at most one shift), so a forgotten mute cannot leave a camera unwatched.
// - It needs a reason; who muted, why and until when is in the activity log.
// Detections are still received and the camera stays Online while muted.
public static class MuteRules
{
    public const int MinMinutes = 15;
    public const int MaxMinutes = 12 * 60;   // one shift
    public const int ReasonMinLength = 3;
    public const int ReasonMaxLength = 200;

    public static readonly IReadOnlyList<DetectionType> PausableTypes = [DetectionType.PPE];

    public static bool IsMuted(this Camera camera, DateTime now) => camera.MutedUntil > now;

    // True when a detection of this type must not create an alert because the camera is muted.
    public static bool Pauses(this Camera camera, DetectionType type, DateTime now)
        => camera.IsMuted(now) && PausableTypes.Contains(type);
}
