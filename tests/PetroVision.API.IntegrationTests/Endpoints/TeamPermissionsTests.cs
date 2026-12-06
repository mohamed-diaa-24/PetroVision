using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using PetroVision.API.IntegrationTests.Infrastructure;

namespace PetroVision.API.IntegrationTests.Endpoints;

// Seed, Unit 1: Ahmed S. (Active: Reassign, Announce), Mona K. (Active: Cameras), Omar H. (Expired).
// Each test gets its own database, so the order of the tests does not matter.
public sealed class TeamPermissionsTests
{
    private static async Task<(PetroVisionApiFactory Factory, HttpClient Manager)> StartAsync()
    {
        var factory = new PetroVisionApiFactory();
        var client = factory.CreateClient();
        return (factory, client.WithToken(await client.LoginAsync(DemoUsers.Manager)));
    }

    private static async Task<Dictionary<string, JsonElement>> AgentsAsync(HttpClient manager, string status = "")
    {
        var list = await manager.GetFromJsonAsync<List<JsonElement>>($"/api/Agents{status}");
        return list!.ToDictionary(a => a.GetProperty("fullName").GetString()!);
    }

    private static string[] Permissions(JsonElement agent)
        => agent.GetProperty("permissions").EnumerateArray().Select(p => p.GetString()!).ToArray();

    [Fact]
    public async Task Saving_the_same_permissions_keeps_the_agent_signed_in()
    {
        var (factory, manager) = await StartAsync();
        using var _ = factory;
        var ahmed = (await AgentsAsync(manager))["Ahmed S."];

        var agent = factory.CreateClient();
        agent.WithToken(await agent.LoginAsync(DemoUsers.Agent));

        var response = await manager.PutAsJsonAsync($"/api/Agents/{ahmed.GetProperty("id").GetInt32()}/permissions",
            new { permissions = new[] { "PostAnnouncements", "ReassignIncidents" } });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await agent.GetAsync("/api/Auth/me")).StatusCode);
    }

    [Fact]
    public async Task Changing_permissions_signs_the_agent_out_so_the_new_ones_apply()
    {
        var (factory, manager) = await StartAsync();
        using var _ = factory;
        var ahmed = (await AgentsAsync(manager))["Ahmed S."];

        var agent = factory.CreateClient();
        agent.WithToken(await agent.LoginAsync(DemoUsers.Agent));

        await manager.PutAsJsonAsync($"/api/Agents/{ahmed.GetProperty("id").GetInt32()}/permissions",
            new { permissions = new[] { "ViewTeamLogs" } });

        Assert.Equal(HttpStatusCode.Unauthorized, (await agent.GetAsync("/api/Auth/me")).StatusCode);
    }

    [Fact]
    public async Task An_unknown_permission_is_refused()
    {
        var (factory, manager) = await StartAsync();
        using var _ = factory;
        var ahmed = (await AgentsAsync(manager))["Ahmed S."];

        var response = await manager.PutAsJsonAsync($"/api/Agents/{ahmed.GetProperty("id").GetInt32()}/permissions",
            new { permissions = new[] { 99 } });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task The_permissions_table_saves_every_changed_row_together()
    {
        var (factory, manager) = await StartAsync();
        using var _ = factory;
        var agents = await AgentsAsync(manager);

        var response = await manager.PutAsJsonAsync("/api/Agents/permissions", new
        {
            agents = new object[]
            {
                new { agentId = agents["Ahmed S."].GetProperty("id").GetInt32(),
                      permissions = new[] { "EditFloorPlan", "ReassignIncidents", "ViewTeamLogs", "PostAnnouncements" } },
                new { agentId = agents["Mona K."].GetProperty("id").GetInt32(), permissions = Array.Empty<string>() }
            }
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var after = await AgentsAsync(manager);
        Assert.Equal(["EditFloorPlan", "ReassignIncidents", "ViewTeamLogs", "PostAnnouncements"], Permissions(after["Ahmed S."]));
        Assert.Empty(Permissions(after["Mona K."]));
    }

    [Fact]
    public async Task One_expired_agent_in_the_table_saves_nothing()
    {
        var (factory, manager) = await StartAsync();
        using var _ = factory;
        var agents = await AgentsAsync(manager);

        var response = await manager.PutAsJsonAsync("/api/Agents/permissions", new
        {
            agents = new object[]
            {
                new { agentId = agents["Ahmed S."].GetProperty("id").GetInt32(), permissions = new[] { "ManageCameras" } },
                new { agentId = agents["Omar H."].GetProperty("id").GetInt32(), permissions = new[] { "ManageCameras" } }
            }
        });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(["ReassignIncidents", "PostAnnouncements"], Permissions((await AgentsAsync(manager))["Ahmed S."]));
    }

    [Fact]
    public async Task The_same_agent_twice_is_refused()
    {
        var (factory, manager) = await StartAsync();
        using var _ = factory;
        var id = (await AgentsAsync(manager))["Mona K."].GetProperty("id").GetInt32();

        var response = await manager.PutAsJsonAsync("/api/Agents/permissions", new
        {
            agents = new object[] { new { agentId = id, permissions = new[] { "ManageCameras" } }, new { agentId = id, permissions = Array.Empty<string>() } }
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task An_agent_cannot_change_permissions()
    {
        var (factory, _) = await StartAsync();
        using var __ = factory;
        var agent = factory.CreateClient();
        agent.WithToken(await agent.LoginAsync(DemoUsers.Agent));

        var response = await agent.PutAsJsonAsync("/api/Agents/permissions", new { agents = new[] { new { agentId = 1, permissions = Array.Empty<string>() } } });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task The_agent_profile_has_the_department_and_the_incidents_handled()
    {
        var (factory, manager) = await StartAsync();
        using var _ = factory;
        var id = (await AgentsAsync(manager))["Ahmed S."].GetProperty("id").GetInt32();

        var profile = await manager.GetFromJsonAsync<JsonElement>($"/api/Agents/{id}");

        Assert.Equal("Unit 1", profile.GetProperty("department").GetString());
        Assert.True(profile.GetProperty("handledIncidents").GetInt32() >= 0);
        Assert.Equal(["ReassignIncidents", "PostAnnouncements"], Permissions(profile));
    }

    [Fact]
    public async Task A_sign_up_request_opens_for_its_own_manager_only()
    {
        var (factory, manager) = await StartAsync();
        using var _ = factory;
        var pending = await manager.GetFromJsonAsync<List<JsonElement>>("/api/SignupRequests");
        var khaled = pending!.Single(r => r.GetProperty("fullName").GetString() == "Khaled R.");
        var userId = khaled.GetProperty("userId").GetInt32();

        var request = await manager.GetFromJsonAsync<JsonElement>($"/api/SignupRequests/{userId}");
        Assert.Equal(1, request.GetProperty("attempt").GetInt32());
        Assert.Equal(3, request.GetProperty("maxAttempts").GetInt32());

        var owner = factory.CreateClient();
        owner.WithToken(await owner.LoginAsync(DemoUsers.Owner));
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync($"/api/SignupRequests/{userId}")).StatusCode);   // the owner reviews managers
    }
}
