using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using PetroVision.API.IntegrationTests.Infrastructure;

namespace PetroVision.API.IntegrationTests.Endpoints;

// Camera addresses carry the camera's password. Only people who manage cameras may read it.
public sealed class CameraSecretsTests : IClassFixture<PetroVisionApiFactory>
{
    private const string Secret = "S3cretCamPass";
    private readonly PetroVisionApiFactory _factory;

    public CameraSecretsTests(PetroVisionApiFactory factory) => _factory = factory;

    private static readonly (string Email, string Password) Mona = ("mona@petrovision.com", "Agent@123");   // agent with ManageCameras

    private async Task<HttpClient> SignedInAsync((string Email, string Password) user)
    {
        var client = _factory.CreateClient();
        return client.WithToken(await client.LoginAsync(user));
    }

    private async Task<int> CreateCameraWithPasswordAsync()
    {
        var manager = await SignedInAsync(DemoUsers.Manager);
        var response = await manager.PostAsJsonAsync("/api/Cameras", new
        {
            name = $"Secret cam {Guid.NewGuid():N}"[..20],
            location = "Gate C",
            streamUrl = $"rtsp://admin:{Secret}@10.0.0.9:554/stream1",
            liveStreamUrl = "http://ai-ppe:8000/api/v1/stream/video",
            models = new[] { new { type = "PPE" } },
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Contains(Secret, json.RootElement.GetProperty("streamUrl").GetString());   // the manager who created it
        return json.RootElement.GetProperty("id").GetInt32();
    }

    [Fact]
    public async Task An_agent_without_manage_cameras_sees_the_address_with_the_password_masked()
    {
        var id = await CreateCameraWithPasswordAsync();
        var agent = await SignedInAsync(DemoUsers.Agent);

        var list = await agent.GetStringAsync("/api/Cameras");
        var one = await agent.GetStringAsync($"/api/Cameras/{id}");

        Assert.DoesNotContain(Secret, list);
        Assert.DoesNotContain(Secret, one);
        Assert.Contains("rtsp://admin:***@10.0.0.9:554/stream1", one);
        using var json = JsonDocument.Parse(one);
        Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("liveStreamUrl").ValueKind);
        Assert.True(json.RootElement.GetProperty("hasLiveStream").GetBoolean());   // the live view still works
    }

    [Fact]
    public async Task Managers_and_agents_with_manage_cameras_see_the_full_address()
    {
        var id = await CreateCameraWithPasswordAsync();

        Assert.Contains(Secret, await (await SignedInAsync(DemoUsers.Manager)).GetStringAsync($"/api/Cameras/{id}"));
        Assert.Contains(Secret, await (await SignedInAsync(Mona)).GetStringAsync($"/api/Cameras/{id}"));
    }

    [Fact]
    public async Task An_agent_cannot_read_the_password_through_a_camera_request()
    {
        var id = await CreateCameraWithPasswordAsync();
        var agent = await SignedInAsync(DemoUsers.Agent);

        // Asking to remove a camera copies the camera's address into the request.
        var created = await agent.PostAsJsonAsync("/api/CameraRequests", new { type = "Remove", cameraId = id, reason = "Moved" });
        Assert.True(created.IsSuccessStatusCode, await created.Content.ReadAsStringAsync());

        Assert.DoesNotContain(Secret, await created.Content.ReadAsStringAsync());
        Assert.DoesNotContain(Secret, await agent.GetStringAsync("/api/CameraRequests/mine"));
        // The manager reviewing it does see the address.
        Assert.Contains(Secret, await (await SignedInAsync(DemoUsers.Manager)).GetStringAsync("/api/CameraRequests"));
    }
}
