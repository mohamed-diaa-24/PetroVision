using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using PetroVision.BLL.Exceptions;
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

    private static IncidentService Service(PetroVisionDbContext db, User user)
    {
        var current = FakeCurrentUser.For(user);
        var clock = TestClock.Create();
        return new IncidentService(db, current, new AuditLogger(db, current, clock), new RecordingEventNotifier(),
            NullLogger<IncidentService>.Instance, clock);
    }
}
