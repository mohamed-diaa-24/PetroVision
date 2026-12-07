using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using PetroVision.API.IntegrationTests.Infrastructure;
using PetroVision.BLL.DTOs;
using PetroVision.DAL.Enums;

namespace PetroVision.API.IntegrationTests.Endpoints;

public sealed class CameraValidationTests : IClassFixture<PetroVisionApiFactory>
{
    private readonly PetroVisionApiFactory _factory;

    public CameraValidationTests(PetroVisionApiFactory factory) => _factory = factory;

    private async Task<HttpClient> ManagerAsync()
    {
        var client = _factory.CreateClient();
        return client.WithToken(await client.LoginAsync(DemoUsers.Manager));
    }

    private static async Task<JsonElement> ErrorsAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("errors").Clone();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ftp://192.168.1.20/stream1")]
    [InlineData("192.168.1.20:554/stream1")]
    public async Task A_camera_cannot_be_added_without_a_stream_it_can_open(string? streamUrl)
    {
        var manager = await ManagerAsync();

        var response = await manager.PostAsJsonAsync("/api/Cameras", new { name = "Cam no stream", location = "Gate A", streamUrl });

        Assert.True((await ErrorsAsync(response)).TryGetProperty("StreamUrl", out _));
    }

    [Fact]
    public async Task A_camera_cannot_lose_its_stream_on_edit()
    {
        var manager = await ManagerAsync();
        var id = await manager.GetCameraIdAsync(DemoUsers.Unit1PpeCamera);

        var response = await manager.PutAsJsonAsync($"/api/Cameras/{id}", new { name = DemoUsers.Unit1PpeCamera, location = "Gate A", streamUrl = "" });

        Assert.True((await ErrorsAsync(response)).TryGetProperty("StreamUrl", out _));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("[{\"type\":\"PPE\",\"isEnabled\":false}]")]
    [InlineData("[{\"type\":\"PPE\",\"isEnabled\":true},{\"type\":\"PPE\",\"isEnabled\":false}]")]
    public async Task Adding_a_camera_requires_an_effectively_enabled_model(string? models)
    {
        using var manager = await ManagerAsync();
        var payload = new JsonObject { ["name"] = "No model", ["location"] = "Gate A", ["streamUrl"] = "rtsp://demo/cam" };
        if (models is not null) payload["models"] = JsonNode.Parse(models);

        var response = await manager.PostAsJsonAsync("/api/Cameras", payload);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var cameras = await manager.GetFromJsonAsync<List<CameraDto>>("/api/Cameras", HttpClientExtensions.Json);
        Assert.DoesNotContain(cameras!, camera => camera.Name == "No model");
    }

    [Fact]
    public async Task Detection_settings_cannot_disable_the_last_model()
    {
        using var manager = await ManagerAsync();
        var id = await manager.GetCameraIdAsync(DemoUsers.Unit1PpeCamera);
        var route = $"/api/Cameras/{id}";

        Assert.Equal(HttpStatusCode.BadRequest, (await manager.PutAsJsonAsync(route + "/models", Array.Empty<object>())).StatusCode);
        var disabled = new[] { new { type = "PPE", isEnabled = false } };
        Assert.Equal(HttpStatusCode.BadRequest, (await manager.PutAsJsonAsync(route + "/models", disabled)).StatusCode);
        var camera = await manager.GetFromJsonAsync<CameraDto>(route, HttpClientExtensions.Json);
        Assert.Contains(camera!.Models, model => model.IsEnabled);
    }

    [Fact]
    public async Task A_camera_add_request_needs_models_before_review()
    {
        using var agent = _factory.CreateClient();
        agent.WithToken(await agent.LoginAsync(DemoUsers.Agent));
        var request = new { type = "Add", name = "Requested camera", location = "Gate A",
            streamUrl = "rtsp://demo/request", models = Array.Empty<string>() };
        const string path = "/api/CameraRequests";

        Assert.Equal(HttpStatusCode.BadRequest, (await agent.PostAsJsonAsync(path, request)).StatusCode);
        var submitted = await agent.PostAsJsonAsync(path, request with { models = ["Fire"] });
        submitted.EnsureSuccessStatusCode();
        var pending = await submitted.ReadAsync<CameraRequestDto>();

        using var manager = await ManagerAsync();
        var response = await manager.PostAsync($"{path}/{pending.Id}/approve", null);
        response.EnsureSuccessStatusCode();
        var approved = await response.ReadAsync<CameraRequestDto>();
        var camera = await manager.GetFromJsonAsync<CameraDto>($"/api/Cameras/{approved.CameraId}", HttpClientExtensions.Json);
        Assert.Contains(camera!.Models, model => model.IsEnabled && model.Type == DetectionType.Fire);
    }

    [Fact]
    public async Task Unknown_detection_models_are_rejected()
    {
        var manager = await ManagerAsync();
        var id = await manager.GetCameraIdAsync(DemoUsers.Unit1PpeCamera);

        var response = await manager.PutAsJsonAsync($"/api/Cameras/{id}/models", new[] { new { type = 99, isEnabled = true } });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var camera = await manager.GetFromJsonAsync<JsonElement>($"/api/Cameras/{id}");
        Assert.DoesNotContain(camera.GetProperty("models").EnumerateArray(), m => m.GetProperty("type").GetString() == "99");
    }
}
