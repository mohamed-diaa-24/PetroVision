using PetroVision.BLL.Services;
using PetroVision.BLL.Tests.Fakes;
using PetroVision.BLL.Tests.Infrastructure;
using PetroVision.DAL.Entities;
using PetroVision.DAL.Enums;

namespace PetroVision.BLL.Tests.Services;

public sealed class AnalyticsServiceTests
{
    [Fact]
    public async Task First_response_and_period_comparison_use_consistent_cutoffs()
    {
        using var database = new TestDatabase();
        await using var db = database.CreateContext();
        var time = TestClock.Create();
        var now = new DateTime(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc);
        time.SetUtcNow(now);
        var department = await TestData.AddDepartmentAsync(db);
        var manager = await TestData.AddUserAsync(db, UserRole.Manager, department);
        var camera = await TestData.AddCameraAsync(db, department);
        var alert = await TestData.AddAlertAsync(db, camera, DetectionType.PPE, now.AddMinutes(-30), AlertStatus.Dismissed);
        alert.HandledAt = now.AddMinutes(-5);
        await TestData.AddAlertAsync(db, camera, DetectionType.PPE, now.AddDays(-1).AddMinutes(-1));
        await TestData.AddAlertAsync(db, camera, DetectionType.PPE, now.AddDays(-1).AddMinutes(1));
        db.AuditLogs.Add(new AuditLog
        {
            Action = AuditAction.AlertAcknowledged, EntityType = nameof(Alert), EntityId = alert.Id,
            UserId = manager.Id, DepartmentId = department.Id, CreatedAt = now.AddMinutes(-28)
        });
        await db.SaveChangesAsync();

        var report = await new AnalyticsService(db, FakeCurrentUser.For(manager), time).GetAsync(1, department.Id);

        Assert.Equal(1, report.Warnings);
        Assert.Equal(1, report.PreviousWarnings);
        Assert.Equal(0, report.WarningsChangePercent);
        Assert.Equal(1, report.ResponseSampleCount);
        Assert.Equal(120, report.AvgAcknowledgeSeconds);
        Assert.Equal(1, report.FalseAlarms);
    }
}
