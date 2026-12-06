using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using PetroVision.API.IntegrationTests.Infrastructure;
using PetroVision.API.Services;

namespace PetroVision.API.IntegrationTests.Endpoints;

// A stand-in AI engine: answers snapshots and streams of the cameras it knows, counts what it is asked.
public sealed class FakeEngine : HttpMessageHandler
{
    public static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3, 0xFF, 0xD9];
    public HashSet<int> Cameras { get; } = new();
    public List<string> Requests { get; } = new();

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var path = request.RequestUri!.AbsolutePath;
        lock (Requests) Requests.Add(request.RequestUri!.PathAndQuery);
        var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);   // api v1 cameras {id} snapshot|stream
        if (parts.Length == 5 && int.TryParse(parts[3], out var id) && Cameras.Contains(id))
        {
            if (parts[4] == "snapshot")
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Jpeg) });
            if (parts[4] == "stream")
            {
                var body = new ByteArrayContent(Encoding.ASCII.GetBytes("--frame\r\nContent-Type: image/jpeg\r\n\r\n"));
                body.Headers.TryAddWithoutValidation("Content-Type", "multipart/x-mixed-replace; boundary=frame");
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = body });
            }
        }
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
    }
}

public sealed class EngineApiFactory : PetroVisionApiFactory
{
    public FakeEngine Engine { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("AiEngine:Url", "http://ai-engine.test:8000");
        builder.ConfigureTestServices(services =>
        {
            services.AddHttpClient(EngineSnapshots.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => Engine);
            services.AddHttpClient(LiveStream.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => Engine);
        });
    }
}

public sealed class LiveViewTests : IClassFixture<EngineApiFactory>
{
    private readonly EngineApiFactory _factory;

    public LiveViewTests(EngineApiFactory factory) => _factory = factory;

    private async Task<(HttpClient Client, int CameraId)> ManagerWithCameraAsync(string name)
    {
        var client = _factory.CreateClient();
        client = client.WithToken(await client.LoginAsync(DemoUsers.Manager));
        var id = await client.GetCameraIdAsync(name);
        return (client, id);
    }

    private int EngineCalls(string suffix) { lock (_factory.Engine.Requests) return _factory.Engine.Requests.Count(r => r.Contains(suffix)); }

    [Fact]
    public async Task Viewers_share_one_snapshot_per_camera_per_second()
    {
        var (manager, id) = await ManagerWithCameraAsync("Cam 1");
        _factory.Engine.Cameras.Add(id);

        var first = await manager.GetAsync($"/api/Cameras/{id}/snapshot");
        var second = await manager.GetAsync($"/api/Cameras/{id}/snapshot");

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal("image/jpeg", first.Content.Headers.ContentType?.MediaType);
        Assert.Equal(FakeEngine.Jpeg, await second.Content.ReadAsByteArrayAsync());
        Assert.Equal(1, EngineCalls($"/cameras/{id}/snapshot"));
        Assert.Contains("private", first.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task A_camera_the_engine_has_no_picture_of_is_a_404()
    {
        var (manager, id) = await ManagerWithCameraAsync("Cam 4");

        var response = await manager.GetAsync($"/api/Cameras/{id}/snapshot");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("No picture yet", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Cameras_of_other_departments_are_never_asked_for()
    {
        var (manager, _) = await ManagerWithCameraAsync("Cam 1");
        var before = EngineCalls("/cameras/999999/");

        var response = await manager.GetAsync("/api/Cameras/999999/snapshot");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(before, EngineCalls("/cameras/999999/"));
    }

    [Fact]
    public async Task Snapshots_need_a_signed_in_user()
    {
        var (_, id) = await ManagerWithCameraAsync("Cam 1");

        var response = await _factory.CreateClient().GetAsync($"/api/Cameras/{id}/snapshot");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task The_live_view_uses_the_engine_when_the_camera_has_no_stream_of_its_own()
    {
        var (manager, id) = await ManagerWithCameraAsync("Cam 2");
        _factory.Engine.Cameras.Add(id);

        var response = await manager.GetAsync($"/api/Cameras/{id}/live", HttpCompletionOption.ResponseHeadersRead);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.StartsWith("multipart/x-mixed-replace", response.Content.Headers.ContentType?.ToString());
        Assert.Equal(1, EngineCalls($"/cameras/{id}/stream?fps={LiveStream.Fps}"));
    }

    [Fact]
    public async Task A_media_token_opens_pictures_and_video_and_nothing_else()
    {
        var (manager, id) = await ManagerWithCameraAsync("Cam 1");
        _factory.Engine.Cameras.Add(id);

        var issued = await manager.PostAsync("/api/Auth/media-token", null);
        Assert.Equal(HttpStatusCode.OK, issued.StatusCode);
        var body = await issued.Content.ReadFromJsonAsync<JsonElement>();
        var token = body.GetProperty("token").GetString()!;
        var lifetime = body.GetProperty("expiresAt").GetDateTime().ToUniversalTime() - DateTime.UtcNow;
        Assert.InRange(lifetime.TotalMinutes, 8, 11);

        var anonymous = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await anonymous.GetAsync($"/api/Cameras/{id}/snapshot?access_token={token}")).StatusCode);

        // Not the rest of the API, not even through the header, and it cannot mint itself a longer life.
        var withMedia = _factory.CreateClient().WithToken(token);
        Assert.Equal(HttpStatusCode.Unauthorized, (await withMedia.GetAsync("/api/Cameras")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await withMedia.PostAsync("/api/Auth/media-token", null)).StatusCode);
    }
}
