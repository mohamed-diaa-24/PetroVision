using PetroVision.BLL.DTOs;

namespace PetroVision.API.Hubs;

public record CamerasChangedPayload(string Action, int CameraId, CameraDto? Camera);
