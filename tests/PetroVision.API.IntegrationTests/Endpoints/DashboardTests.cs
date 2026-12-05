using System.Net;
using System.Text.Json;
using PetroVision.API.IntegrationTests.Infrastructure;

namespace PetroVision.API.IntegrationTests.Endpoints;

public sealed class DashboardTests : IClassFixture<PetroVisionApiFactory>
{
    private readonly PetroVisionApiFactory _factory;

    public DashboardTests(PetroVisionApiFactory factory) => _factory = factory;

    private async Task<HttpClient> SignedInAsync((string Email, string Password) user)
    {
        var client = _factory.CreateClient();
        return client.WithToken(await client.LoginAsync(user));
    }

    [Fact]
    public async Task Manager_gets_the_department_dashboard_with_the_attention_section()
    {
        var client = await SignedInAsync(DemoUsers.Manager);

        var response = await client.GetAsync("/api/Dashboard");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = json.RootElement;
        Assert.Equal("Unit 1", root.GetProperty("departmentName").GetString());
        Assert.False(root.GetProperty("needsSetup").GetBoolean());
        Assert.True(root.GetProperty("cameras").GetArrayLength() > 0);
        Assert.Equal(JsonValueKind.Object, root.GetProperty("attention").ValueKind);
        Assert.Equal(JsonValueKind.String, root.GetProperty("modelTypes")[0].ValueKind);   // enums as names
    }

    [Fact]
    public async Task The_dashboard_never_sends_camera_stream_addresses()
    {
        var client = await SignedInAsync(DemoUsers.Agent);

        var body = await client.GetStringAsync("/api/Dashboard");

        // RTSP addresses carry the camera's user name and password; agents must not receive them here.
        Assert.DoesNotContain("streamUrl", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("rtsp://", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Agents_get_no_attention_section()
    {
        var client = await SignedInAsync(DemoUsers.Agent);

        using var json = JsonDocument.Parse(await client.GetStringAsync("/api/Dashboard"));

        Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("attention").ValueKind);
    }

    [Fact]
    public async Task The_owner_uses_the_owner_dashboard()
    {
        var client = await SignedInAsync(DemoUsers.Owner);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/Dashboard")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/Dashboard/owner")).StatusCode);
    }
}
