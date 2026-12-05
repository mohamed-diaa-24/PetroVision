using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using PetroVision.API.IntegrationTests.Infrastructure;

namespace PetroVision.API.IntegrationTests.Endpoints;

public sealed class CameraMuteTests : IClassFixture<PetroVisionApiFactory>
{
    private readonly PetroVisionApiFactory _factory;

    public CameraMuteTests(PetroVisionApiFactory factory) => _factory = factory;

    private async Task<HttpClient> SignedInAsync((string Email, string Password) user)
    {
        var client = _factory.CreateClient();
        return client.WithToken(await client.LoginAsync(user));
    }

    // A camera of its own per test, so tests do not share mute state.
    private async Task<int> NewPpeCameraAsync(HttpClient manager)
    {
        var response = await manager.PostAsJsonAsync("/api/Cameras", new
        {
            name = $"Mute cam {Guid.NewGuid():N}"[..18],
            location = "Gate A",
            streamUrl = "rtsp://demo/mute",
            models = new[] { new { type = "PPE", isEnabled = true, confidenceThreshold = 0.7, cooldownMinutes = 2, evidenceRetentionDays = 30 } },
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.ReadAsync<HttpClientExtensions.CameraItem>()).Id;
    }

    [Fact]
    public async Task Muting_without_a_duration_and_reason_is_a_validation_error()
    {
        var manager = await SignedInAsync(DemoUsers.Manager);
        var id = await NewPpeCameraAsync(manager);

        var response = await manager.PatchAsJsonAsync($"/api/Cameras/{id}/mute", new { isMuted = true });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var errors = json.RootElement.GetProperty("errors");
        Assert.True(errors.TryGetProperty("DurationMinutes", out _));
        Assert.True(errors.TryGetProperty("Reason", out _));
    }

    [Fact]
    public async Task A_manager_mutes_for_a_set_time_and_the_ai_engine_is_told()
    {
        var manager = await SignedInAsync(DemoUsers.Manager);
        var id = await NewPpeCameraAsync(manager);

        var response = await manager.PatchAsJsonAsync($"/api/Cameras/{id}/mute",
            new { isMuted = true, durationMinutes = 60, reason = "Scaffolding work" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var camera = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(camera.RootElement.GetProperty("isMuted").GetBoolean());
        Assert.Equal("Scaffolding work", camera.RootElement.GetProperty("muteReason").GetString());
        Assert.Equal(JsonValueKind.String, camera.RootElement.GetProperty("mutedUntil").ValueKind);

        var engine = _factory.CreateClient().WithApiKey();
        using var config = JsonDocument.Parse(await engine.GetStringAsync($"/api/Detections/config/{id}"));
        Assert.True(config.RootElement.GetProperty("isMuted").GetBoolean());
    }

    [Fact]
    public async Task An_agent_without_manage_cameras_cannot_mute()
    {
        var manager = await SignedInAsync(DemoUsers.Manager);
        var id = await NewPpeCameraAsync(manager);
        var agent = await SignedInAsync(DemoUsers.Agent);

        var response = await agent.PatchAsJsonAsync($"/api/Cameras/{id}/mute",
            new { isMuted = true, durationMinutes = 60, reason = "Scaffolding work" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task A_muted_camera_ignores_ppe_but_still_raises_a_fall_incident()
    {
        var manager = await SignedInAsync(DemoUsers.Manager);
        var id = await NewPpeCameraAsync(manager);
        await manager.PutAsJsonAsync($"/api/Cameras/{id}/models", new[]
        {
            new { type = "PPE", isEnabled = true, confidenceThreshold = 0.7, cooldownMinutes = 2, evidenceRetentionDays = 30 },
            new { type = "Fall", isEnabled = true, confidenceThreshold = 0.7, cooldownMinutes = 2, evidenceRetentionDays = 30 },
        });
        await manager.PatchAsJsonAsync($"/api/Cameras/{id}/mute", new { isMuted = true, durationMinutes = 30, reason = "Crane lift" });
        var engine = _factory.CreateClient().WithApiKey();

        var ppe = await engine.PostAsJsonAsync("/api/Detections", new { cameraId = id, type = "PPE", confidence = 0.9 });
        var fall = await engine.PostAsJsonAsync("/api/Detections", new { cameraId = id, type = "Fall", confidence = 0.9 });

        Assert.Contains("IgnoredMuted", await ppe.Content.ReadAsStringAsync());
        Assert.Contains("IncidentCreated", await fall.Content.ReadAsStringAsync());
    }
}
