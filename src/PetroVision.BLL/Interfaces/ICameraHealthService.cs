namespace PetroVision.BLL.Interfaces;

public interface ICameraHealthService
{
    // Marks Online cameras whose last heartbeat is older than offlineAfter as Offline and tells the
    // dashboards. Returns how many cameras changed.
    Task<int> MarkSilentCamerasOfflineAsync(TimeSpan offlineAfter, CancellationToken ct = default);

    // Clears mutes whose time is up, logs it and tells the dashboards. Returns how many ended.
    // (Detections already stop being paused at MutedUntil; this keeps the stored state and the screens in step.)
    Task<int> EndExpiredMutesAsync(CancellationToken ct = default);
}
