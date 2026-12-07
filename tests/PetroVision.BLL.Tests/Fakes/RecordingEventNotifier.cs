using PetroVision.BLL.DTOs;
using PetroVision.BLL.Interfaces;
using PetroVision.DAL.Enums;

namespace PetroVision.BLL.Tests.Fakes;

// Remembers which real-time events a service sent, in order.
public sealed class RecordingEventNotifier : IEventNotifier
{
    public Task NotesChangedAsync(int departmentId, string kind) => Task.CompletedTask;
    public List<string> Events { get; } = new();

    public Task AlertCreatedAsync(int departmentId, AlertDto alert) => Record(nameof(AlertCreatedAsync));
    public Task AlertUpdatedAsync(int departmentId, AlertDto alert) => Record(nameof(AlertUpdatedAsync));
    public Task IncidentCreatedAsync(int departmentId, IncidentDto incident) => Record(nameof(IncidentCreatedAsync));
    public Task IncidentUpdatedAsync(int departmentId, IncidentDto incident) => Record(nameof(IncidentUpdatedAsync));

    public Task CameraStatusChangedAsync(int departmentId, int cameraId, CameraHealth health, DateTime? lastSeenAt)
        => Record(nameof(CameraStatusChangedAsync));

    public Task CamerasChangedAsync(int departmentId, string action, int cameraId, CameraDto? camera)
        => Record(nameof(CamerasChangedAsync));

    public Task TeamRequestsChangedAsync(int? departmentId, string kind) => Record(nameof(TeamRequestsChangedAsync));

    private Task Record(string name)
    {
        Events.Add(name);
        return Task.CompletedTask;
    }
}
