using System.Net;
using System.Net.Http.Json;
using PetroVision.API.IntegrationTests.Infrastructure;

namespace PetroVision.API.IntegrationTests.Endpoints;

public sealed class AuthenticationTests : IClassFixture<PetroVisionApiFactory>
{
    private readonly PetroVisionApiFactory _factory;

    public AuthenticationTests(PetroVisionApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Protected_endpoint_without_a_token_is_401()
    {
        var response = await _factory.CreateClient().GetAsync("/api/Cameras");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Manager_logs_in_and_reads_the_cameras_of_his_department()
    {
        var client = _factory.CreateClient();
        client.WithToken(await client.LoginAsync(DemoUsers.Manager));

        var cameras = await client.GetFromJsonAsync<List<HttpClientExtensions.CameraItem>>("/api/Cameras", HttpClientExtensions.Json);

        Assert.Contains(cameras!, c => c.Name == DemoUsers.Unit1PpeCamera);
        Assert.DoesNotContain(cameras!, c => c.Name.StartsWith("U2-"));   // another department
    }

    [Fact]
    public async Task Wrong_password_is_401()
    {
        var response = await _factory.CreateClient().PostAsJsonAsync("/api/Auth/login",
            new { identifier = DemoUsers.Manager.Email, password = "not-the-password" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Token_in_the_query_string_is_ignored_outside_hub_evidence_and_live_view()
    {
        var client = _factory.CreateClient();
        var token = await client.LoginAsync(DemoUsers.Agent);

        var response = await client.GetAsync($"/api/Cameras?access_token={token}");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Owner_cannot_use_staff_endpoints()
    {
        var client = _factory.CreateClient();
        client.WithToken(await client.LoginAsync(DemoUsers.Owner));

        var response = await client.GetAsync("/api/Alerts");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
