using Microsoft.Extensions.Time.Testing;
using PetroVision.BLL.DTOs;
using PetroVision.BLL.Exceptions;
using PetroVision.BLL.Services;
using PetroVision.BLL.Tests.Fakes;
using PetroVision.BLL.Tests.Infrastructure;
using PetroVision.DAL.Entities;
using PetroVision.DAL.Enums;

namespace PetroVision.BLL.Tests.Services;

public sealed class DashboardServiceTests : IDisposable
{
    private readonly TestDatabase _database = new();
    private readonly FakeTimeProvider _time = TestClock.Create();

    public void Dispose() => _database.Dispose();

    private async Task<DashboardDto> DashboardForAsync(User user)
    {
        await using var db = _database.CreateContext();
        return await new DashboardService(db, FakeCurrentUser.For(user), _time).GetOperationsAsync();
    }

    private async Task<(Department Department, User Manager, User Agent)> DepartmentAsync()
    {
        await using var db = _database.CreateContext();
        var department = await TestData.AddDepartmentAsync(db);
        var manager = await TestData.AddUserAsync(db, UserRole.Manager, department);
        var agent = await TestData.AddUserAsync(db, UserRole.Agent, department);
        return (department, manager, agent);
    }

    private async Task<Camera> CameraAsync(Department department, CameraHealth health, params CameraModelConfig[] models)
    {
        await using var db = _database.CreateContext();
        var camera = await TestData.AddCameraAsync(db, department, models);
        camera.Health = health;
        camera.LastSeenAt = _time.UtcNow();
        await db.SaveChangesAsync();
        return camera;
    }

    private async Task<Incident> IncidentAsync(Camera camera, IncidentStatus status, DateTime createdAt, IncidentType type = IncidentType.Fall)
    {
        await using var db = _database.CreateContext();
        var incident = new Incident { CameraId = camera.Id, Type = type, Status = status, Confidence = 0.9, CreatedAt = createdAt };
        db.Incidents.Add(incident);
        await db.SaveChangesAsync();
        return incident;
    }

    private async Task AlertAsync(Camera camera, DetectionType type, AlertLevel level, AlertStatus status = AlertStatus.New, int minutesAgo = 1)
    {
        await using var db = _database.CreateContext();
        var alert = await TestData.AddAlertAsync(db, camera, type, _time.UtcNow().AddMinutes(-minutesAgo), status);
        alert.Level = level;
        await db.SaveChangesAsync();
    }

    // ---------- setup ----------

    [Fact]
    public async Task A_department_without_cameras_needs_setup()
    {
        var (_, manager, _) = await DepartmentAsync();

        var dashboard = await DashboardForAsync(manager);

        Assert.True(dashboard.NeedsSetup);
        Assert.Equal(0, dashboard.Setup.CamerasAdded);
    }

    [Fact]
    public async Task Cameras_without_an_enabled_model_still_need_setup()
    {
        var (department, manager, _) = await DepartmentAsync();
        await CameraAsync(department, CameraHealth.Online);
        await CameraAsync(department, CameraHealth.Online, TestData.Model(DetectionType.PPE, enabled: false));

        var dashboard = await DashboardForAsync(manager);

        Assert.True(dashboard.NeedsSetup);
        Assert.Equal(2, dashboard.Setup.CamerasAdded);
        Assert.Equal(0, dashboard.Setup.CamerasWithModels);
    }

    [Fact]
    public async Task One_camera_with_a_model_completes_setup()
    {
        var (department, manager, _) = await DepartmentAsync();
        await CameraAsync(department, CameraHealth.Offline, TestData.Model(DetectionType.PPE));

        Assert.False((await DashboardForAsync(manager)).NeedsSetup);
    }

    // ---------- counters ----------

    [Fact]
    public async Task Active_alerts_are_split_by_level_and_handled_ones_are_not_counted()
    {
        var (department, manager, _) = await DepartmentAsync();
        var camera = await CameraAsync(department, CameraHealth.Online, TestData.Model(DetectionType.PPE));
        await AlertAsync(camera, DetectionType.PPE, AlertLevel.Low);
        await AlertAsync(camera, DetectionType.PPE, AlertLevel.Low);
        await AlertAsync(camera, DetectionType.PPE, AlertLevel.Medium);
        await AlertAsync(camera, DetectionType.Smoke, AlertLevel.High);
        await AlertAsync(camera, DetectionType.PPE, AlertLevel.Medium, AlertStatus.Acknowledged);
        await AlertAsync(camera, DetectionType.PPE, AlertLevel.Medium, AlertStatus.Dismissed);

        var dashboard = await DashboardForAsync(manager);

        Assert.Equal(4, dashboard.ActiveAlerts);
        Assert.Equal(2, dashboard.ActiveAlertsByLevel.Low);
        Assert.Equal(1, dashboard.ActiveAlertsByLevel.Medium);
        Assert.Equal(1, dashboard.ActiveAlertsByLevel.High);
    }

    [Fact]
    public async Task Models_running_counts_model_types_on_online_cameras()
    {
        var (department, manager, _) = await DepartmentAsync();
        await CameraAsync(department, CameraHealth.Online, TestData.Model(DetectionType.PPE), TestData.Model(DetectionType.Fall));
        await CameraAsync(department, CameraHealth.Online, TestData.Model(DetectionType.PPE));
        await CameraAsync(department, CameraHealth.Online, TestData.Model(DetectionType.Smoke, enabled: false));
        await CameraAsync(department, CameraHealth.Offline, TestData.Model(DetectionType.Fire));

        var dashboard = await DashboardForAsync(manager);

        // 3 camera-model pairs run, but they are 2 models: PPE and Fall.
        Assert.Equal(2, dashboard.ModelsRunning);
        Assert.Equal(new[] { DetectionType.PPE, DetectionType.Fall }, dashboard.ModelTypes);
        Assert.Equal(3, dashboard.CamerasOnline);
        Assert.Equal(4, dashboard.CamerasTotal);
    }

    // ---------- incidents and events ----------

    [Fact]
    public async Task The_banner_shows_the_newest_incident_nobody_acknowledged()
    {
        var (department, manager, _) = await DepartmentAsync();
        var camera = await CameraAsync(department, CameraHealth.Online, TestData.Model(DetectionType.Fall));
        await IncidentAsync(camera, IncidentStatus.Active, _time.UtcNow().AddMinutes(-10));
        var newest = await IncidentAsync(camera, IncidentStatus.Active, _time.UtcNow().AddMinutes(-2));
        await IncidentAsync(camera, IncidentStatus.Acknowledged, _time.UtcNow().AddMinutes(-1));
        await IncidentAsync(camera, IncidentStatus.Closed, _time.UtcNow());

        var dashboard = await DashboardForAsync(manager);

        Assert.Equal(3, dashboard.OpenIncidents);
        Assert.NotNull(dashboard.ActiveIncident);
        Assert.Equal(newest.Id, dashboard.ActiveIncident.Id);
        Assert.Equal("Fall detected", dashboard.ActiveIncident.Title);
        Assert.Equal(camera.Id, dashboard.ActiveIncident.CameraId);
    }

    [Fact]
    public async Task No_banner_once_every_incident_is_acknowledged()
    {
        var (department, manager, _) = await DepartmentAsync();
        var camera = await CameraAsync(department, CameraHealth.Online, TestData.Model(DetectionType.Fall));
        await IncidentAsync(camera, IncidentStatus.Acknowledged, _time.UtcNow());

        Assert.Null((await DashboardForAsync(manager)).ActiveIncident);
    }

    [Fact]
    public async Task Latest_events_mix_alerts_and_incidents_newest_first_with_their_status()
    {
        var (department, manager, _) = await DepartmentAsync();
        var camera = await CameraAsync(department, CameraHealth.Online, TestData.Model(DetectionType.PPE));
        await AlertAsync(camera, DetectionType.PPE, AlertLevel.Low, minutesAgo: 5);
        await AlertAsync(camera, DetectionType.Smoke, AlertLevel.High, AlertStatus.Acknowledged, minutesAgo: 3);
        await IncidentAsync(camera, IncidentStatus.Active, _time.UtcNow().AddMinutes(-1), IncidentType.Other);

        var events = (await DashboardForAsync(manager)).LatestEvents;

        Assert.Equal(new[] { "Incident reported", "Smoke detected", "PPE missing" }, events.Select(e => e.Title));
        Assert.Equal(new[] { "INCIDENT", "HIGH", "LOW" }, events.Select(e => e.Level));
        Assert.Equal(new[] { "Active", "Acknowledged", "New" }, events.Select(e => e.Status));
        Assert.All(events, e => Assert.Equal(camera.Id, e.CameraId));
    }

    [Fact]
    public async Task Another_department_is_never_mixed_in()
    {
        var (department, manager, _) = await DepartmentAsync();
        var (other, _, _) = await DepartmentAsync();
        await CameraAsync(department, CameraHealth.Online, TestData.Model(DetectionType.PPE));
        var otherCamera = await CameraAsync(other, CameraHealth.Online, TestData.Model(DetectionType.Fall));
        await AlertAsync(otherCamera, DetectionType.PPE, AlertLevel.Medium);
        await IncidentAsync(otherCamera, IncidentStatus.Active, _time.UtcNow());

        var dashboard = await DashboardForAsync(manager);

        Assert.Equal(0, dashboard.ActiveAlerts);
        Assert.Equal(0, dashboard.OpenIncidents);
        Assert.Null(dashboard.ActiveIncident);
        Assert.Empty(dashboard.LatestEvents);
        Assert.Single(dashboard.Cameras);
    }

    // ---------- cameras ----------

    [Fact]
    public async Task Cameras_list_only_enabled_models()
    {
        var (department, agent, _) = await DepartmentAsync();
        await CameraAsync(department, CameraHealth.Online, TestData.Model(DetectionType.Fall), TestData.Model(DetectionType.PPE, enabled: false));

        var camera = Assert.Single((await DashboardForAsync(agent)).Cameras);

        Assert.Equal(new[] { DetectionType.Fall }, camera.Models);
    }

    // ---------- needs your attention ----------

    [Fact]
    public async Task Managers_see_requests_waiting_for_them()
    {
        var (department, manager, agent) = await DepartmentAsync();
        await using (var db = _database.CreateContext())
        {
            await TestData.AddUserAsync(db, UserRole.Agent, department, UserStatus.Pending);
            await TestData.AddUserAsync(db, UserRole.Agent, department, UserStatus.Pending);
            await TestData.AddUserAsync(db, UserRole.Manager, department, UserStatus.Pending);   // reviewed by the owner
            db.CameraRequests.Add(new CameraRequest { DepartmentId = department.Id, RequestedById = agent.Id, Name = "Cam 9", Location = "Gate", StreamUrl = "rtsp://x" });
            db.CameraRequests.Add(new CameraRequest { DepartmentId = department.Id, RequestedById = agent.Id, Name = "Cam 8", Location = "Gate", StreamUrl = "rtsp://x", Status = RequestStatus.Approved });
            await db.SaveChangesAsync();
        }

        var attention = (await DashboardForAsync(manager)).Attention;

        Assert.NotNull(attention);
        Assert.Equal(2, attention.PendingSignups);
        Assert.Equal(1, attention.PendingCameraRequests);
        Assert.Equal(new[] { agent.FullName }, attention.CameraRequesters);
    }

    [Fact]
    public async Task Agents_get_no_attention_section()
    {
        var (_, _, agent) = await DepartmentAsync();

        Assert.Null((await DashboardForAsync(agent)).Attention);
    }

    [Fact]
    public async Task A_user_without_a_department_is_refused()
    {
        await using var db = _database.CreateContext();
        var homeless = await TestData.AddUserAsync(db, UserRole.Agent, department: null);

        await Assert.ThrowsAsync<ForbiddenException>(() => DashboardForAsync(homeless));
    }

    [Fact]
    public async Task A_muted_camera_shows_until_when_and_why_and_stops_once_the_time_is_up()
    {
        var (department, manager, _) = await DepartmentAsync();
        var camera = await CameraAsync(department, CameraHealth.Online, TestData.Model(DetectionType.PPE));
        await using (var db = _database.CreateContext())
        {
            var row = await db.Cameras.FindAsync(camera.Id);
            row!.MutedUntil = _time.UtcNow().AddMinutes(30);
            row.MuteReason = "Crane lift at gate A";
            await db.SaveChangesAsync();
        }

        var muted = Assert.Single((await DashboardForAsync(manager)).Cameras);
        Assert.True(muted.IsMuted);
        Assert.Equal(_time.UtcNow().AddMinutes(30), muted.MutedUntil);
        Assert.Equal("Crane lift at gate A", muted.MuteReason);

        _time.Advance(TimeSpan.FromMinutes(31));   // even before the watchdog clears it

        var after = Assert.Single((await DashboardForAsync(manager)).Cameras);
        Assert.False(after.IsMuted);
        Assert.Null(after.MutedUntil);
        Assert.Null(after.MuteReason);
    }
}
