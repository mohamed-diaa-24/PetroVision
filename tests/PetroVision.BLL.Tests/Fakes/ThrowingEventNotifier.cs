using PetroVision.BLL.DTOs;
using PetroVision.BLL.Interfaces;
using PetroVision.DAL.Enums;

namespace PetroVision.BLL.Tests.Fakes;

// SignalR is down: every push fails. Services must still succeed.
public sealed class ThrowingEventNotifier : IEventNotifier
{
    public Task NotesChangedAsync(int departmentId, string kind) => throw new InvalidOperationException("SignalR unavailable");
    private static Task Fail() => throw new InvalidOperationException("Real-time push failed.");

    public Task AlertCreatedAsync(int departmentId, AlertDto alert) => Fail();
    public Task AlertUpdatedAsync(int departmentId, AlertDto alert) => Fail();
    public Task IncidentCreatedAsync(int departmentId, IncidentDto incident) => Fail();
    public Task IncidentUpdatedAsync(int departmentId, IncidentDto incident) => Fail();
    public Task CameraStatusChangedAsync(int departmentId, int cameraId, CameraHealth health, DateTime? lastSeenAt) => Fail();
    public Task CamerasChangedAsync(int departmentId, string action, int cameraId, CameraDto? camera) => Fail();
    public Task TeamRequestsChangedAsync(int? departmentId, string kind) => Fail();
}
