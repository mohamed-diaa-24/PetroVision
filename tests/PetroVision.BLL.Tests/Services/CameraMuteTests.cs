using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using PetroVision.BLL.DTOs;
using PetroVision.BLL.Exceptions;
using PetroVision.BLL.Services;
using PetroVision.BLL.Tests.Fakes;
using PetroVision.BLL.Tests.Infrastructure;
using PetroVision.DAL.Entities;
using PetroVision.DAL.Enums;

namespace PetroVision.BLL.Tests.Services;

public sealed class CameraMuteTests : IDisposable
{
    private readonly TestDatabase _database = new();
    private readonly FakeTimeProvider _time = TestClock.Create();
    private readonly RecordingEventNotifier _events = new();

    public void Dispose() => _database.Dispose();

    private async Task<(User Manager, Camera Camera)> SetupAsync(params CameraModelConfig[] models)
    {
        await using var db = _database.CreateContext();
        var department = await TestData.AddDepartmentAsync(db);
        var manager = await TestData.AddUserAsync(db, UserRole.Manager, department);
        var camera = await TestData.AddCameraAsync(db, department,
            models.Length > 0 ? models : [TestData.Model(DetectionType.PPE), TestData.Model(DetectionType.Fall)]);
        return (manager, camera);
    }

    private async Task<CameraDto> SetMuteAsync(User user, Camera camera, MuteCameraDto dto)
    {
        await using var db = _database.CreateContext();
        var current = FakeCurrentUser.For(user);
        var service = new CameraService(db, current, new AuditLogger(db, current, _time), _events,
            NullLogger<CameraService>.Instance, _time);
        return await service.SetMuteAsync(camera.Id, dto);
    }

    private static MuteCameraDto Mute(int minutes = 60, string reason = "Scaffolding at gate A")
        => new() { IsMuted = true, DurationMinutes = minutes, Reason = reason };

    [Fact]
    public async Task Muting_pauses_ppe_until_a_set_time_with_the_reason_in_the_log()
    {
        var (manager, camera) = await SetupAsync();

        var dto = await SetMuteAsync(manager, camera, Mute(90));

        Assert.True(dto.IsMuted);
        Assert.Equal(_time.UtcNow().AddMinutes(90), dto.MutedUntil);
        Assert.Equal("Scaffolding at gate A", dto.MuteReason);
        Assert.Contains("CamerasChangedAsync", _events.Events);

        await using var db = _database.CreateContext();
        var log = await db.AuditLogs.SingleAsync(a => a.Action == AuditAction.CameraMuted);
        Assert.Equal(manager.Id, log.UserId);
        Assert.Contains("Scaffolding at gate A", log.Details);
        Assert.Contains("90 min", log.Details);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(14)]
    [InlineData(12 * 60 + 1)]
    public async Task The_duration_must_be_15_minutes_to_12_hours(int minutes)
    {
        var (manager, camera) = await SetupAsync();

        await Assert.ThrowsAsync<BadRequestException>(() => SetMuteAsync(manager, camera, Mute(minutes)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("ok")]
    public async Task A_reason_is_required(string reason)
    {
        var (manager, camera) = await SetupAsync();

        await Assert.ThrowsAsync<BadRequestException>(() => SetMuteAsync(manager, camera, Mute(reason: reason)));
    }

    [Fact]
    public async Task A_camera_without_ppe_detection_cannot_be_muted()
    {
        // Only fire and smoke: there is nothing mute could pause, and they are never paused.
        var (manager, camera) = await SetupAsync(TestData.Model(DetectionType.Fire), TestData.Model(DetectionType.Smoke));

        var error = await Assert.ThrowsAsync<BadRequestException>(() => SetMuteAsync(manager, camera, Mute()));
        Assert.Contains("cannot be muted", error.Message);
    }

    [Fact]
    public async Task Muting_again_replaces_the_time_and_reason()
    {
        var (manager, camera) = await SetupAsync();
        await SetMuteAsync(manager, camera, Mute(60, "First reason"));

        var dto = await SetMuteAsync(manager, camera, Mute(30, "Second reason"));

        Assert.Equal(_time.UtcNow().AddMinutes(30), dto.MutedUntil);
        Assert.Equal("Second reason", dto.MuteReason);
    }

    [Fact]
    public async Task Unmuting_resumes_ppe_alerts_right_away()
    {
        var (manager, camera) = await SetupAsync();
        await SetMuteAsync(manager, camera, Mute());

        var dto = await SetMuteAsync(manager, camera, new MuteCameraDto { IsMuted = false });

        Assert.False(dto.IsMuted);
        Assert.Null(dto.MutedUntil);
        await using var db = _database.CreateContext();
        Assert.Null((await db.Cameras.SingleAsync(c => c.Id == camera.Id)).MutedUntil);
        Assert.Single(db.AuditLogs.Where(a => a.Action == AuditAction.CameraUnmuted));
    }

    [Fact]
    public async Task Unmuting_a_camera_that_is_not_muted_changes_nothing()
    {
        var (manager, camera) = await SetupAsync();

        var dto = await SetMuteAsync(manager, camera, new MuteCameraDto { IsMuted = false });

        Assert.False(dto.IsMuted);
        await using var db = _database.CreateContext();
        Assert.Empty(db.AuditLogs);
        Assert.Empty(_events.Events);
    }

    [Fact]
    public void The_request_is_validated_before_it_reaches_the_service()
    {
        var results = new List<System.ComponentModel.DataAnnotations.ValidationResult>();
        var dto = new MuteCameraDto { IsMuted = true };

        System.ComponentModel.DataAnnotations.Validator.TryValidateObject(dto, new(dto), results, validateAllProperties: true);

        Assert.Contains(results, r => r.MemberNames.Contains(nameof(MuteCameraDto.DurationMinutes)));
        Assert.Contains(results, r => r.MemberNames.Contains(nameof(MuteCameraDto.Reason)));
        Assert.Empty(Validate(new MuteCameraDto { IsMuted = false }));   // unmuting needs nothing else
    }

    private static List<System.ComponentModel.DataAnnotations.ValidationResult> Validate(MuteCameraDto dto)
    {
        var results = new List<System.ComponentModel.DataAnnotations.ValidationResult>();
        System.ComponentModel.DataAnnotations.Validator.TryValidateObject(dto, new(dto), results, validateAllProperties: true);
        return results;
    }
}
