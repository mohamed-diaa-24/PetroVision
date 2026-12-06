using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using PetroVision.BLL.DTOs;
using PetroVision.BLL.Exceptions;
using PetroVision.BLL.Interfaces;
using PetroVision.BLL.Services;
using PetroVision.BLL.Tests.Fakes;
using PetroVision.BLL.Tests.Infrastructure;
using PetroVision.DAL.Entities;
using PetroVision.DAL.Enums;

namespace PetroVision.BLL.Tests.Services;

public sealed class DetectionServiceTests : IDisposable
{
    private readonly TestDatabase _database = new();
    private readonly FakeTimeProvider _time = TestClock.Create();
    private readonly RecordingEventNotifier _events = new();

    public void Dispose() => _database.Dispose();

    // Every call uses a new DbContext, like a new request from the AI engine.
    private async Task<DetectionResultDto> DetectAsync(DetectionDto dto, IEventNotifier? events = null)
    {
        await using var db = _database.CreateContext();
        var service = new DetectionService(db, events ?? _events, NullLogger<DetectionService>.Instance, _time);
        return await service.ProcessAsync(dto);
    }

    private async Task<Camera> CameraWithAsync(params CameraModelConfig[] models)
    {
        await using var db = _database.CreateContext();
        var department = await TestData.AddDepartmentAsync(db);
        return await TestData.AddCameraAsync(db, department, models);
    }

    private static DetectionDto Detection(Camera camera, DetectionType type, double confidence = 0.9, int? trackId = null)
        => new() { CameraId = camera.Id, Type = type, Confidence = confidence, TrackId = trackId };

    // ---------- model and threshold rules ----------

    [Theory]
    [InlineData(0.90, AlertLevel.Medium)]
    [InlineData(0.75, AlertLevel.Medium)]
    [InlineData(0.74, AlertLevel.Low)]
    public async Task Ppe_above_threshold_creates_alert_with_level_from_confidence(double confidence, AlertLevel expected)
    {
        var camera = await CameraWithAsync(TestData.Model(DetectionType.PPE, threshold: 0.7));

        var result = await DetectAsync(Detection(camera, DetectionType.PPE, confidence));

        Assert.Equal(DetectionOutcome.AlertCreated, result.Outcome);
        await using var db = _database.CreateContext();
        var alert = await db.Alerts.SingleAsync(a => a.Id == result.Id);
        Assert.Equal(expected, alert.Level);
        Assert.Equal(AlertStatus.New, alert.Status);
        Assert.Equal("Missing PPE", alert.Reason);
        Assert.Equal(_time.UtcNow(), alert.CreatedAt);
    }

    [Fact]
    public async Task Confidence_below_threshold_is_ignored()
    {
        var camera = await CameraWithAsync(TestData.Model(DetectionType.PPE, threshold: 0.7));

        var result = await DetectAsync(Detection(camera, DetectionType.PPE, confidence: 0.69));

        Assert.Equal(DetectionOutcome.IgnoredLowConfidence, result.Outcome);
        await using var db = _database.CreateContext();
        Assert.False(await db.Alerts.AnyAsync());
    }

    [Fact]
    public async Task Disabled_model_is_ignored()
    {
        var camera = await CameraWithAsync(TestData.Model(DetectionType.PPE, enabled: false));

        var result = await DetectAsync(Detection(camera, DetectionType.PPE));

        Assert.Equal(DetectionOutcome.IgnoredModelDisabled, result.Outcome);
    }

    [Fact]
    public async Task Model_not_assigned_to_the_camera_is_ignored()
    {
        var camera = await CameraWithAsync(TestData.Model(DetectionType.PPE));

        var result = await DetectAsync(Detection(camera, DetectionType.Smoke));

        Assert.Equal(DetectionOutcome.IgnoredModelDisabled, result.Outcome);
    }

    [Fact]
    public async Task Smoke_is_always_a_high_alert()
    {
        var camera = await CameraWithAsync(TestData.Model(DetectionType.Smoke, threshold: 0.5));

        var result = await DetectAsync(Detection(camera, DetectionType.Smoke, confidence: 0.55));

        Assert.Equal(DetectionOutcome.AlertCreated, result.Outcome);
        await using var db = _database.CreateContext();
        var alert = await db.Alerts.SingleAsync();
        Assert.Equal(AlertLevel.High, alert.Level);
        Assert.Equal("Smoke detected", alert.Reason);
    }

    [Fact]
    public async Task Confirmed_smoke_can_notify_again_after_acknowledgement()
    {
        var camera = await CameraWithAsync(TestData.Model(DetectionType.Smoke, cooldownMinutes: 5));
        var detection = Detection(camera, DetectionType.Smoke);
        var first = await DetectAsync(detection);
        Assert.Equal(DetectionOutcome.AlertCreated, first.Outcome);
        Assert.Equal(DetectionOutcome.IgnoredDuplicate, (await DetectAsync(detection)).Outcome);

        await using (var db = _database.CreateContext())
        {
            var department = await db.Departments.SingleAsync();
            var agent = await TestData.AddUserAsync(db, UserRole.Agent, department);
            var user = FakeCurrentUser.For(agent);
            var service = new AlertService(db, user, new AuditLogger(db, user, _time), _events,
                NullLogger<AlertService>.Instance, _time);
            await service.AcknowledgeAsync(first.Id!.Value);
        }

        var second = await DetectAsync(detection);
        Assert.Equal(DetectionOutcome.AlertCreated, second.Outcome);
        Assert.NotEqual(first.Id, second.Id);
        Assert.Equal(2, _events.Events.Count(name => name == nameof(IEventNotifier.AlertCreatedAsync)));
    }

    // ---------- alert cooldown ----------

    [Fact]
    public async Task Second_alert_inside_the_cooldown_is_a_duplicate()
    {
        var camera = await CameraWithAsync(TestData.Model(DetectionType.PPE, cooldownMinutes: 2));

        var first = await DetectAsync(Detection(camera, DetectionType.PPE));
        _time.Advance(TimeSpan.FromMinutes(1));
        var second = await DetectAsync(Detection(camera, DetectionType.PPE));

        Assert.Equal(DetectionOutcome.AlertCreated, first.Outcome);
        Assert.Equal(DetectionOutcome.IgnoredDuplicate, second.Outcome);
    }

    [Fact]
    public async Task Cooldown_still_applies_at_exactly_the_cooldown_length()
    {
        var camera = await CameraWithAsync(TestData.Model(DetectionType.PPE, cooldownMinutes: 2));

        await DetectAsync(Detection(camera, DetectionType.PPE));
        _time.Advance(TimeSpan.FromMinutes(2));
        var atBoundary = await DetectAsync(Detection(camera, DetectionType.PPE));

        Assert.Equal(DetectionOutcome.IgnoredDuplicate, atBoundary.Outcome);
    }

    [Fact]
    public async Task New_alert_is_created_after_the_cooldown()
    {
        var camera = await CameraWithAsync(TestData.Model(DetectionType.PPE, cooldownMinutes: 2));

        await DetectAsync(Detection(camera, DetectionType.PPE));
        _time.Advance(TimeSpan.FromMinutes(2) + TimeSpan.FromSeconds(1));
        var later = await DetectAsync(Detection(camera, DetectionType.PPE));

        Assert.Equal(DetectionOutcome.AlertCreated, later.Outcome);
    }

    [Fact]
    public async Task Cooldown_is_per_worker_when_the_ai_sends_a_track_id()
    {
        var camera = await CameraWithAsync(TestData.Model(DetectionType.PPE, cooldownMinutes: 2));

        var worker7 = await DetectAsync(Detection(camera, DetectionType.PPE, trackId: 7));
        var worker8 = await DetectAsync(Detection(camera, DetectionType.PPE, trackId: 8));
        var worker7Again = await DetectAsync(Detection(camera, DetectionType.PPE, trackId: 7));

        Assert.Equal(DetectionOutcome.AlertCreated, worker7.Outcome);
        Assert.Equal(DetectionOutcome.AlertCreated, worker8.Outcome);
        Assert.Equal(DetectionOutcome.IgnoredDuplicate, worker7Again.Outcome);
    }

    [Fact]
    public async Task Zero_cooldown_creates_an_alert_every_time()
    {
        var camera = await CameraWithAsync(TestData.Model(DetectionType.PPE, cooldownMinutes: 0));

        var first = await DetectAsync(Detection(camera, DetectionType.PPE));
        var second = await DetectAsync(Detection(camera, DetectionType.PPE));

        Assert.Equal(DetectionOutcome.AlertCreated, first.Outcome);
        Assert.Equal(DetectionOutcome.AlertCreated, second.Outcome);
    }

    // ---------- incidents ----------

    [Fact]
    public async Task Fire_creates_an_incident()
    {
        var camera = await CameraWithAsync(TestData.Model(DetectionType.Fire));

        var result = await DetectAsync(Detection(camera, DetectionType.Fire));

        Assert.Equal(DetectionOutcome.IncidentCreated, result.Outcome);
        await using var db = _database.CreateContext();
        var incident = await db.Incidents.SingleAsync();
        Assert.Equal(IncidentType.Fire, incident.Type);
        Assert.Equal(IncidentStatus.Active, incident.Status);
        Assert.Contains(nameof(IEventNotifier.IncidentCreatedAsync), _events.Events);
    }

    [Fact]
    public async Task No_new_incident_while_the_same_type_is_still_open()
    {
        var camera = await CameraWithAsync(TestData.Model(DetectionType.Fire, cooldownMinutes: 2));

        await DetectAsync(Detection(camera, DetectionType.Fire));
        _time.Advance(TimeSpan.FromHours(1));   // long after the cooldown, but the first one is still open
        var second = await DetectAsync(Detection(camera, DetectionType.Fire));

        Assert.Equal(DetectionOutcome.IgnoredDuplicate, second.Outcome);
    }

    [Fact]
    public async Task New_incident_after_the_open_one_is_closed_and_the_cooldown_passed()
    {
        var camera = await CameraWithAsync(TestData.Model(DetectionType.Fire, cooldownMinutes: 2));
        await DetectAsync(Detection(camera, DetectionType.Fire));

        await using (var db = _database.CreateContext())
        {
            var open = await db.Incidents.SingleAsync();
            open.Status = IncidentStatus.Closed;
            await db.SaveChangesAsync();
        }

        _time.Advance(TimeSpan.FromMinutes(3));
        var result = await DetectAsync(Detection(camera, DetectionType.Fire));

        Assert.Equal(DetectionOutcome.IncidentCreated, result.Outcome);
    }

    // ---------- camera state and real-time events ----------

    [Fact]
    public async Task Detection_marks_the_camera_online_and_sends_events()
    {
        var camera = await CameraWithAsync(TestData.Model(DetectionType.PPE));   // starts Offline

        await DetectAsync(Detection(camera, DetectionType.PPE));

        await using var db = _database.CreateContext();
        var saved = await db.Cameras.SingleAsync(c => c.Id == camera.Id);
        Assert.Equal(CameraHealth.Online, saved.Health);
        Assert.Equal(_time.UtcNow(), saved.LastSeenAt);
        Assert.Equal(
            new[] { nameof(IEventNotifier.CameraStatusChangedAsync), nameof(IEventNotifier.AlertCreatedAsync) },
            _events.Events);
    }

    [Fact]
    public async Task Ignored_detection_still_counts_as_a_heartbeat()
    {
        var camera = await CameraWithAsync(TestData.Model(DetectionType.PPE, threshold: 0.9));

        await DetectAsync(Detection(camera, DetectionType.PPE, confidence: 0.5));

        await using var db = _database.CreateContext();
        Assert.Equal(CameraHealth.Online, (await db.Cameras.SingleAsync(c => c.Id == camera.Id)).Health);
    }

    [Fact]
    public async Task Failing_realtime_push_does_not_fail_the_detection()
    {
        var camera = await CameraWithAsync(TestData.Model(DetectionType.PPE));

        var result = await DetectAsync(Detection(camera, DetectionType.PPE), new ThrowingEventNotifier());

        Assert.Equal(DetectionOutcome.AlertCreated, result.Outcome);
        await using var db = _database.CreateContext();
        Assert.True(await db.Alerts.AnyAsync(a => a.Id == result.Id));
    }

    [Fact]
    public async Task Deleted_camera_is_not_found()
    {
        var camera = await CameraWithAsync(TestData.Model(DetectionType.PPE));
        await using (var db = _database.CreateContext())
        {
            (await db.Cameras.SingleAsync(c => c.Id == camera.Id)).IsDeleted = true;
            await db.SaveChangesAsync();
        }

        await Assert.ThrowsAsync<NotFoundException>(() => DetectAsync(Detection(camera, DetectionType.PPE)));
    }

    [Fact]
    public async Task Offline_heartbeat_clears_the_fps()
    {
        var camera = await CameraWithAsync(TestData.Model(DetectionType.PPE));

        await using (var db = _database.CreateContext())
        {
            var service = new DetectionService(db, _events, NullLogger<DetectionService>.Instance, _time);
            await service.HeartbeatAsync(new HeartbeatDto { CameraId = camera.Id, IsOnline = true, Fps = 9.5 });
            await service.HeartbeatAsync(new HeartbeatDto { CameraId = camera.Id, IsOnline = false, Fps = 9.5 });
        }

        await using var check = _database.CreateContext();
        var saved = await check.Cameras.SingleAsync(c => c.Id == camera.Id);
        Assert.Equal(CameraHealth.Offline, saved.Health);
        Assert.Null(saved.LastFps);
    }

    // ---------- muted cameras (MuteRules) ----------

    private async Task MuteAsync(Camera camera, TimeSpan forHowLong)
    {
        await using var db = _database.CreateContext();
        var row = await db.Cameras.SingleAsync(c => c.Id == camera.Id);
        row.MutedUntil = _time.UtcNow() + forHowLong;
        row.MuteReason = "Maintenance";
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task A_muted_camera_creates_no_ppe_alert_but_stays_online()
    {
        var camera = await CameraWithAsync(TestData.Model(DetectionType.PPE));
        await MuteAsync(camera, TimeSpan.FromHours(1));

        var result = await DetectAsync(Detection(camera, DetectionType.PPE));

        Assert.Equal(DetectionOutcome.IgnoredMuted, result.Outcome);
        await using var db = _database.CreateContext();
        Assert.Empty(db.Alerts.Where(a => a.CameraId == camera.Id));
        Assert.Equal(CameraHealth.Online, (await db.Cameras.SingleAsync(c => c.Id == camera.Id)).Health);
    }

    [Theory]
    [InlineData(DetectionType.Fall, DetectionOutcome.IncidentCreated)]
    [InlineData(DetectionType.Fire, DetectionOutcome.IncidentCreated)]
    [InlineData(DetectionType.Smoke, DetectionOutcome.AlertCreated)]
    public async Task Life_safety_detections_are_never_muted(DetectionType type, DetectionOutcome expected)
    {
        var camera = await CameraWithAsync(TestData.Model(DetectionType.PPE), TestData.Model(type));
        await MuteAsync(camera, TimeSpan.FromHours(1));

        var result = await DetectAsync(Detection(camera, type));

        Assert.Equal(expected, result.Outcome);
    }

    [Fact]
    public async Task Ppe_alerts_come_back_the_moment_the_mute_ends()
    {
        var camera = await CameraWithAsync(TestData.Model(DetectionType.PPE));
        await MuteAsync(camera, TimeSpan.FromMinutes(15));

        _time.Advance(TimeSpan.FromMinutes(15));   // no need to wait for the watchdog

        Assert.Equal(DetectionOutcome.AlertCreated, (await DetectAsync(Detection(camera, DetectionType.PPE))).Outcome);
    }
}
