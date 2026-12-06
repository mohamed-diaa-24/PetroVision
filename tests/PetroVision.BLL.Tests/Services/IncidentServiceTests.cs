using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using PetroVision.BLL.Exceptions;
using PetroVision.BLL.DTOs;
using PetroVision.BLL.Interfaces;
using PetroVision.BLL.Services;
using PetroVision.BLL.Tests.Fakes;
using PetroVision.BLL.Tests.Infrastructure;
using PetroVision.DAL.Context;
using PetroVision.DAL.Entities;
using PetroVision.DAL.Enums;

namespace PetroVision.BLL.Tests.Services;

public sealed class IncidentServiceTests
{
    [Fact]
    public async Task Two_operators_acknowledging_the_same_active_record_have_one_winner()
    {
        using var database = new TestDatabase();
        await using var first = database.CreateContext();
        var department = await TestData.AddDepartmentAsync(first);
        var camera = await TestData.AddCameraAsync(first, department);
        var manager = await TestData.AddUserAsync(first, UserRole.Manager, department);
        var agent = await TestData.AddUserAsync(first, UserRole.Agent, department);
        var incident = new Incident { CameraId = camera.Id, Type = IncidentType.Fire };
        first.Incidents.Add(incident);
        await first.SaveChangesAsync();

        await using var second = database.CreateContext();
        await second.Incidents.SingleAsync(); // Both operators have read the active row.
        await Service(first, agent).AcknowledgeAsync(incident.Id);
        await Assert.ThrowsAsync<ConflictException>(() => Service(second, manager).AcknowledgeAsync(incident.Id));

        await using var verify = database.CreateContext();
        Assert.Equal(agent.Id, (await verify.Incidents.SingleAsync()).HandlerId);
        Assert.Single(await verify.AuditLogs.Where(log => log.Action == AuditAction.IncidentAcknowledged).ToListAsync());
    }

    [Fact]
    public async Task Failed_creation_audit_rolls_back_the_incident()
    {
        using var database = new TestDatabase();
        await using var db = database.CreateContext();
        var department = await TestData.AddDepartmentAsync(db);
        var camera = await TestData.AddCameraAsync(db, department);
        var agent = await TestData.AddUserAsync(db, UserRole.Agent, department);
        var service = Service(db, agent, new FailingAudit());
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateAsync(
            new CreateIncidentDto { CameraId = camera.Id, Type = IncidentType.Other }));
        await using var verify = database.CreateContext();
        Assert.False(await verify.Incidents.AnyAsync());
    }

    private sealed class FailingAudit : IAuditLogger
    {
        public void Add(AuditAction action, string entityType, int? entityId, string item,
            string? details = null, int? departmentId = null, int? actorUserId = null)
            => throw new InvalidOperationException("Audit failure");
    }

    private static IncidentService Service(PetroVisionDbContext db, User user, IAuditLogger? audit = null)
    {
        var current = FakeCurrentUser.For(user);
        var clock = TestClock.Create();
        return new IncidentService(db, current, audit ?? new AuditLogger(db, current, clock), new RecordingEventNotifier(),
            NullLogger<IncidentService>.Instance, clock);
    }
}
