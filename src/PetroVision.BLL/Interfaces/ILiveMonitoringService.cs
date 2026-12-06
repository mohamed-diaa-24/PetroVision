using PetroVision.BLL.DTOs;

namespace PetroVision.BLL.Interfaces;

public interface ILiveMonitoringService
{
    Task<LiveCameraPageDto> GetPageAsync(LiveCameraQueryDto query);
    Task<CameraOverviewDto> GetOverviewAsync(int cameraId);
    /// <summary>Throws NotFound unless the camera exists in the user's department (cheap: for every snapshot).</summary>
    Task EnsureVisibleAsync(int cameraId);
}
