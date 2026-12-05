namespace PetroVision.API.Services;

public class CameraHealthOptions
{
    public const string SectionName = "CameraHealth";

    // A camera with no heartbeat or detection for this long is shown as Offline.
    // The AI engine reports every 10 s (BACKEND_HEARTBEAT_SEC), so 45 s tolerates a few lost heartbeats.
    // 0 turns the offline check off (mutes still end on time).
    public int OfflineAfterSeconds { get; set; } = 45;
}
