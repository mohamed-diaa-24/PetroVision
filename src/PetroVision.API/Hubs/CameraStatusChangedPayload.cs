using PetroVision.DAL.Enums;

namespace PetroVision.API.Hubs;

// Serialized as camelCase: { cameraId, health, lastSeenAt } and { action, cameraId, camera }
public record CameraStatusChangedPayload(int CameraId, CameraHealth Health, DateTime? LastSeenAt);
