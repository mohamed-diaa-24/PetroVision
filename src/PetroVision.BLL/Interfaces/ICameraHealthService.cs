namespace PetroVision.BLL.Interfaces;

public interface ICameraHealthService
{
    // Marks Online cameras whose last heartbeat is older than offlineAfter as Offline and tells the
    // dashboards. Returns how many cameras changed.
    Task<int> MarkSilentCamerasOfflineAsync(TimeSpan offlineAfter, CancellationToken ct = default);
}
