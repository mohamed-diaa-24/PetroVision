using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using PetroVision.BLL.Exceptions;
using PetroVision.BLL.Interfaces;
using PetroVision.BLL.Services;
using PetroVision.BLL.Tests.Fakes;
using PetroVision.BLL.Tests.Infrastructure;
using PetroVision.DAL.Entities;
using PetroVision.DAL.Enums;

namespace PetroVision.BLL.Tests.Services;

public sealed class AlertServiceTests : IDisposable
{
    private readonly TestDatabase _database = new();
    private readonly FakeTimeProvider _time = TestClock.Create();
    private readonly RecordingEventNotifier _events = new();

    private Camera _camera = null!;
    private User _agent = null!;

    public void Dispose() => _database.Dispose();

    private async Task ArrangeAsync()
    {
        await using var db = _database.CreateContext();
        var department = await TestData.AddDepartmentAsync(db);
        _camera = await TestData.AddCameraAsync(db, department, TestData.Model(DetectionType.PPE));
        _agent = await TestData.AddUserAsync(db, UserRole.Agent, department);
    }

    private async Task<Alert> AlertAsync(DetectionType type = DetectionType.PPE, AlertStatus status = AlertStatus.New)
    {
        await using var db = _database.CreateContext();
        return await TestData.AddAlertAsync(db, _camera, type, _time.UtcNow().AddMinutes(-5), status);
    }

    private async Task<T> AsAsync<T>(User user, Func<AlertService, Task<T>> action)
    {
        await using var db = _database.CreateContext();
        var current = FakeCurrentUser.For(user);
        var service = new AlertService(db, current, new AuditLogger(db, current, _time), _events,
            NullLogger<AlertService>.Instance, _time);
        return await action(service);
    }

    [Fact]
    public async Task Acknowledge_records_who_and_when_and_writes_the_audit_log()
    {
        await ArrangeAsync();
        var alert = await AlertAsync();

        var result = await AsAsync(_agent, s => s.AcknowledgeAsync(alert.Id));

        Assert.Equal(AlertStatus.Acknowledged, result.Status);
        Assert.Equal(_time.UtcNow(), result.HandledAt);

        await using var db = _database.CreateContext();
        var saved = await db.Alerts.SingleAsync(a => a.Id == alert.Id);
        Assert.Equal(_agent.Id, saved.HandledById);
        Assert.True(await db.AuditLogs.AnyAsync(l => l.Action == AuditAction.AlertAcknowledged
                                                     && l.EntityId == alert.Id && l.UserId == _agent.Id));
        Assert.Contains(nameof(IEventNotifier.AlertUpdatedAsync), _events.Events);
    }

    [Fact]
    public async Task Only_new_alerts_can_be_acknowledged()
    {
        await ArrangeAsync();
        var alert = await AlertAsync(status: AlertStatus.Acknowledged);

        await Assert.ThrowsAsync<ConflictException>(() => AsAsync(_agent, s => s.AcknowledgeAsync(alert.Id)));
    }

    [Fact]
    public async Task Alerts_of_another_department_are_not_found()
    {
        await ArrangeAsync();
        var alert = await AlertAsync();

        User outsider;
        await using (var db = _database.CreateContext())
        {
            var otherDepartment = await TestData.AddDepartmentAsync(db);
            outsider = await TestData.AddUserAsync(db, UserRole.Manager, otherDepartment);
        }

        await Assert.ThrowsAsync<NotFoundException>(() => AsAsync(outsider, s => s.AcknowledgeAsync(alert.Id)));
        await Assert.ThrowsAsync<NotFoundException>(() => AsAsync(outsider, s => s.GetByIdAsync(alert.Id)));
    }

    [Fact]
    public async Task Escalating_smoke_opens_a_fire_incident_and_acknowledges_the_alert()
    {
        await ArrangeAsync();
        var alert = await AlertAsync(DetectionType.Smoke);

        var incident = await AsAsync(_agent, s => s.EscalateAsync(alert.Id));

        Assert.Equal(IncidentType.Fire, incident.Type);
        await using var db = _database.CreateContext();
        var saved = await db.Incidents.SingleAsync(i => i.Id == incident.Id);
        Assert.Equal(alert.Id, saved.SourceAlertId);
        Assert.Equal(_time.UtcNow(), saved.CreatedAt);
        Assert.Equal(AlertStatus.Acknowledged, (await db.Alerts.SingleAsync(a => a.Id == alert.Id)).Status);
    }

    [Fact]
    public async Task An_alert_can_be_escalated_only_once()
    {
        await ArrangeAsync();
        var alert = await AlertAsync();
        var incident = await AsAsync(_agent, s => s.EscalateAsync(alert.Id));

        await Assert.ThrowsAsync<ConflictException>(() => AsAsync(_agent, s => s.EscalateAsync(alert.Id)));
        await Assert.ThrowsAsync<ConflictException>(() => AsAsync(_agent, s => s.DismissAsync(alert.Id, DismissReason.Reflection)));
        Assert.Equal(incident.Id, (await AsAsync(_agent, s => s.GetByIdAsync(alert.Id))).IncidentId);
    }

    [Fact]
    public async Task A_stale_dismissal_cannot_overwrite_an_acknowledgement_or_write_an_audit()
    {
        await ArrangeAsync();
        var alert = await AlertAsync();
        await using var stale = _database.CreateContext();
        await stale.Alerts.SingleAsync(a => a.Id == alert.Id);
        await AsAsync(_agent, s => s.AcknowledgeAsync(alert.Id));

        var user = FakeCurrentUser.For(_agent);
        var service = new AlertService(stale, user, new AuditLogger(stale, user, _time), _events,
            NullLogger<AlertService>.Instance, _time);
        await Assert.ThrowsAsync<ConflictException>(() => service.DismissAsync(alert.Id, DismissReason.Reflection));
        await using var verify = _database.CreateContext();
        Assert.Equal(AlertStatus.Acknowledged, (await verify.Alerts.SingleAsync(a => a.Id == alert.Id)).Status);
        Assert.False(await verify.AuditLogs.AnyAsync(l => l.Action == AuditAction.AlertDismissed));
    }

    [Fact]
    public async Task Dismissed_alerts_cannot_be_escalated()
    {
        await ArrangeAsync();
        var alert = await AlertAsync(status: AlertStatus.Dismissed);

        await Assert.ThrowsAsync<ConflictException>(() => AsAsync(_agent, s => s.EscalateAsync(alert.Id)));
    }

    [Fact]
    public async Task Dismiss_keeps_the_reason()
    {
        await ArrangeAsync();
        var alert = await AlertAsync();

        var result = await AsAsync(_agent, s => s.DismissAsync(alert.Id, DismissReason.Reflection));

        Assert.Equal(AlertStatus.Dismissed, result.Status);
        Assert.Equal(DismissReason.Reflection, result.DismissReason);
    }
}
