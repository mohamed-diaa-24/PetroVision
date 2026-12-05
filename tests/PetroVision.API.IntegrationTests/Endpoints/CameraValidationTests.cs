using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using PetroVision.API.IntegrationTests.Infrastructure;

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
