using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using PetroVision.API.IntegrationTests.Infrastructure;

namespace PetroVision.API.IntegrationTests.Endpoints;

// Seed, Unit 1: Cam 1 Gate A, Cam 2 Zone A (a New PPE alert), Cam 3 Zone B (an Active fall incident),
// Cam 4 Yard (Offline), Cam 5 Zone C (only a Closed fire incident).
public sealed class LiveMonitoringTests : IClassFixture<PetroVisionApiFactory>
{
    private readonly PetroVisionApiFactory _factory;

    public LiveMonitoringTests(PetroVisionApiFactory factory) => _factory = factory;

    private async Task<HttpClient> SignedInAsync((string Email, string Password) who)
    {
        var client = _factory.CreateClient();
        return client.WithToken(await client.LoginAsync(who));
    }

    private static async Task<JsonElement> PageAsync(HttpClient client, string query)
    {
        var response = await client.GetAsync($"/api/Cameras/live?{query}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static string[] Names(JsonElement page)
        => page.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("name").GetString()!).ToArray();

    [Fact]
    public async Task The_grid_counts_every_filter_and_shows_what_needs_attention()
    {
        var page = await PageAsync(await SignedInAsync(DemoUsers.Manager), "pageSize=9");

        var counts = page.GetProperty("counts");
        Assert.Equal(5, counts.GetProperty("all").GetInt32());
        Assert.Equal(1, counts.GetProperty("warning").GetInt32());
        Assert.Equal(1, counts.GetProperty("incident").GetInt32());
        Assert.Equal(1, counts.GetProperty("offline").GetInt32());
        Assert.Equal(["Cam 1", "Cam 2", "Cam 3", "Cam 4", "Cam 5"], Names(page));     // stable order: by name

        var items = page.GetProperty("items").EnumerateArray().ToDictionary(i => i.GetProperty("name").GetString()!);
        Assert.Equal(1, items["Cam 2"].GetProperty("openAlerts").GetInt32());
        Assert.Equal("Fall detected", items["Cam 3"].GetProperty("activeIncident").GetProperty("title").GetString());
        Assert.Equal(JsonValueKind.Null, items["Cam 5"].GetProperty("activeIncident").ValueKind);   // closed ones do not count
        Assert.Equal("Offline", items["Cam 4"].GetProperty("health").GetString());
    }

    [Theory]
    [InlineData("Warning", "Cam 2")]
    [InlineData("Incident", "Cam 3")]
    [InlineData("Offline", "Cam 4")]
    public async Task A_filter_shows_only_its_cameras(string filter, string camera)
    {
        var page = await PageAsync(await SignedInAsync(DemoUsers.Agent), $"filter={filter}");

        Assert.Equal([camera], Names(page));
        Assert.Equal(1, page.GetProperty("totalItems").GetInt32());
    }

    [Fact]
    public async Task Pages_are_cut_in_the_database_and_a_page_past_the_end_shows_the_last()
    {
        var client = await SignedInAsync(DemoUsers.Manager);

        var second = await PageAsync(client, "page=2&pageSize=2");
        Assert.Equal(["Cam 3", "Cam 4"], Names(second));
        Assert.Equal(3, second.GetProperty("totalPages").GetInt32());
        Assert.Equal(5, second.GetProperty("totalItems").GetInt32());

        var past = await PageAsync(client, "page=40&pageSize=2");
        Assert.Equal(3, past.GetProperty("page").GetInt32());
        Assert.Equal(["Cam 5"], Names(past));
    }

    [Fact]
    public async Task Search_matches_name_or_location_ignoring_case_and_counts_follow_it()
    {
        var client = await SignedInAsync(DemoUsers.Manager);

        var zones = await PageAsync(client, "search=ZONE");
        Assert.Equal(["Cam 2", "Cam 3", "Cam 5"], Names(zones));
        Assert.Equal(0, zones.GetProperty("counts").GetProperty("offline").GetInt32());

        // % and _ are literal, not wildcards
        Assert.Empty(Names(await PageAsync(client, "search=%25")));
    }

    [Theory]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=49")]
    [InlineData("page=0")]
    [InlineData("filter=Everything")]
    public async Task Bad_paging_is_a_400(string query)
    {
        var response = await (await SignedInAsync(DemoUsers.Manager)).GetAsync($"/api/Cameras/live?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task The_owner_and_other_departments_do_not_see_unit_1()
    {
        var owner = await SignedInAsync(DemoUsers.Owner);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync("/api/Cameras/live")).StatusCode);

        var manager = await SignedInAsync(DemoUsers.Manager);
        var otherUnit = (await manager.GetFromJsonAsync<JsonElement>("/api/Cameras/live"))
            .GetProperty("items").EnumerateArray().Any(i => i.GetProperty("name").GetString()!.StartsWith("U2-"));
        Assert.False(otherUnit);
    }

    [Fact]
    public async Task A_camera_overview_has_its_latest_events_newest_first()
    {
        var manager = await SignedInAsync(DemoUsers.Manager);
        var id = await manager.GetCameraIdAsync("Cam 3");

        var overview = await manager.GetFromJsonAsync<JsonElement>($"/api/Cameras/{id}/overview");

        Assert.Equal("Cam 3", overview.GetProperty("camera").GetProperty("name").GetString());
        var events = overview.GetProperty("latestEvents").EnumerateArray().ToList();
        Assert.True(events.Count > 0);
        Assert.All(events, e => Assert.Equal(id, e.GetProperty("cameraId").GetInt32()));
        var times = events.Select(e => e.GetProperty("time").GetDateTime()).ToList();
        Assert.Equal(times.OrderByDescending(t => t), times);
    }

    [Fact]
    public async Task A_camera_that_is_not_in_the_department_has_no_overview()
    {
        var manager = await SignedInAsync(DemoUsers.Manager);

        Assert.Equal(HttpStatusCode.NotFound, (await manager.GetAsync("/api/Cameras/999999/overview")).StatusCode);
    }
}
