using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using PetroVision.BLL.Services;
using PetroVision.DAL.Context;
using PetroVision.BLL.Tests.Fakes;
using PetroVision.BLL.Tests.Infrastructure;
using PetroVision.DAL.Entities;
using PetroVision.DAL.Enums;

namespace PetroVision.BLL.Tests.Services;

public sealed class CameraHealthServiceTests : IDisposable
{
    private static readonly TimeSpan OfflineAfter = TimeSpan.FromSeconds(45);

    private readonly TestDatabase _database = new();
    private readonly FakeTimeProvider _time = TestClock.Create();
    private readonly RecordingEventNotifier _events = new();

    public void Dispose() => _database.Dispose();

    private CameraHealthService Service(PetroVisionDbContext db)
        => new(db, _events, new AuditLogger(db, FakeCurrentUser.Anonymous, _time), NullLogger<CameraHealthService>.Instance, _time);

    private async Task<int> CheckAsync()
    {
        await using var db = _database.CreateContext();
        return await Service(db).MarkSilentCamerasOfflineAsync(OfflineAfter);
    }

    private async Task<int> EndMutesAsync()
    {
        await using var db = _database.CreateContext();
        return await Service(db).EndExpiredMutesAsync();
    }

    private async Task<Camera> CameraAsync(CameraHealth health, DateTime? lastSeenAt, bool deleted = false)
    {
        await using var db = _database.CreateContext();
        var department = await TestData.AddDepartmentAsync(db);
        var camera = await TestData.AddCameraAsync(db, department, TestData.Model(DetectionType.PPE));
        camera.Health = health;
        camera.LastSeenAt = lastSeenAt;
        camera.LastFps = 12;
        camera.IsDeleted = deleted;
        await db.SaveChangesAsync();
        return camera;
    }

    private async Task<Camera> ReloadAsync(Camera camera)
    {
        await using var db = _database.CreateContext();
        return await db.Cameras.SingleAsync(c => c.Id == camera.Id);
    }

    [Fact]
    public async Task A_camera_that_stopped_reporting_goes_offline_and_dashboards_are_told()
    {
        var camera = await CameraAsync(CameraHealth.Online, _time.UtcNow().AddSeconds(-46));

        Assert.Equal(1, await CheckAsync());

        var reloaded = await ReloadAsync(camera);
        Assert.Equal(CameraHealth.Offline, reloaded.Health);
        Assert.Null(reloaded.LastFps);
        Assert.NotNull(reloaded.LastSeenAt);   // kept: the dashboard shows "last seen 21:50"
        Assert.Contains("CameraStatusChangedAsync", _events.Events);
    }

    [Fact]
    public async Task A_camera_reporting_within_the_limit_stays_online()
    {
        var camera = await CameraAsync(CameraHealth.Online, _time.UtcNow().AddSeconds(-30));

        Assert.Equal(0, await CheckAsync());
        Assert.Equal(CameraHealth.Online, (await ReloadAsync(camera)).Health);
        Assert.Empty(_events.Events);
    }

    [Fact]
    public async Task Offline_and_deleted_cameras_are_left_alone()
    {
        await CameraAsync(CameraHealth.Offline, _time.UtcNow().AddHours(-2));
        await CameraAsync(CameraHealth.Online, _time.UtcNow().AddHours(-2), deleted: true);

        Assert.Equal(0, await CheckAsync());
        Assert.Empty(_events.Events);
    }

    [Fact]
    public async Task An_online_camera_that_was_never_seen_goes_offline()
    {
        var camera = await CameraAsync(CameraHealth.Online, lastSeenAt: null);

        Assert.Equal(1, await CheckAsync());
        Assert.Equal(CameraHealth.Offline, (await ReloadAsync(camera)).Health);
    }

    // ---------- mutes ----------

    private async Task<Camera> MutedCameraAsync(DateTime until)
    {
        var camera = await CameraAsync(CameraHealth.Online, _time.UtcNow());
        await using var db = _database.CreateContext();
        var row = await db.Cameras.SingleAsync(c => c.Id == camera.Id);
        row.MutedUntil = until;
        row.MuteReason = "Scaffolding at gate A";
        await db.SaveChangesAsync();
        return row;
    }

    [Fact]
    public async Task A_mute_whose_time_is_up_ends_is_logged_and_dashboards_are_told()
    {
        var camera = await MutedCameraAsync(_time.UtcNow().AddMinutes(-1));

        Assert.Equal(1, await EndMutesAsync());

        var reloaded = await ReloadAsync(camera);
        Assert.Null(reloaded.MutedUntil);
        Assert.Null(reloaded.MuteReason);
        Assert.Contains("CamerasChangedAsync", _events.Events);

        await using var db = _database.CreateContext();
        var log = await db.AuditLogs.SingleAsync(a => a.EntityId == camera.Id && a.Action == AuditAction.CameraUnmuted);
        Assert.Null(log.UserId);                              // done by the system, not a person
        Assert.Equal(camera.DepartmentId, log.DepartmentId);  // shows in that department's activity
    }

    [Fact]
    public async Task A_running_mute_is_left_alone()
    {
        var camera = await MutedCameraAsync(_time.UtcNow().AddMinutes(30));

        Assert.Equal(0, await EndMutesAsync());
        Assert.NotNull((await ReloadAsync(camera)).MutedUntil);
    }
}
