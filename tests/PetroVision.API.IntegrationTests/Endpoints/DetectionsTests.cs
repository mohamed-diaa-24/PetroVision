using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using PetroVision.API.IntegrationTests.Infrastructure;

namespace PetroVision.API.IntegrationTests.Endpoints;

// The AI engine's side of the API: X-Api-Key, JSON and multipart detections, evidence images.
public sealed class DetectionsTests : IClassFixture<PetroVisionApiFactory>
{
    // Smallest input the API accepts as PNG: it only checks the 8-byte signature.
    private static readonly byte[] PngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0];

    private readonly PetroVisionApiFactory _factory;

    // Every test uses its own track id, so the per-worker cooldown never links two tests.
    private static int _nextTrackId = 100;

    public DetectionsTests(PetroVisionApiFactory factory) => _factory = factory;

    private async Task<(HttpClient Manager, int CameraId)> ManagerAndCameraAsync()
    {
        var manager = _factory.CreateClient();
        manager.WithToken(await manager.LoginAsync(DemoUsers.Manager));
        return (manager, await manager.GetCameraIdAsync(DemoUsers.Unit1PpeCamera));
    }

    private static MultipartFormDataContent Multipart(int cameraId, double confidence, byte[]? snapshot)
    {
        var form = new MultipartFormDataContent
        {
            { new StringContent(cameraId.ToString(CultureInfo.InvariantCulture)), "cameraId" },
            { new StringContent("PPE"), "type" },
            { new StringContent(confidence.ToString(CultureInfo.InvariantCulture)), "confidence" },
            { new StringContent("Missing helmet"), "reason" },
            { new StringContent(Interlocked.Increment(ref _nextTrackId).ToString(CultureInfo.InvariantCulture)), "trackId" }
        };

        if (snapshot is not null)
        {
            var image = new ByteArrayContent(snapshot);
            image.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            form.Add(image, "snapshot", "snapshot.png");
        }

        return form;
    }

    [Theory]
    [InlineData(null)]
    [InlineData("wrong-key-but-long-enough")]
    public async Task Detection_without_the_right_api_key_is_401(string? apiKey)
    {
        var client = _factory.CreateClient();
        if (apiKey is not null) client.WithApiKey(apiKey);

        var response = await client.PostAsJsonAsync("/api/Detections", new { cameraId = 1, type = "PPE", confidence = 0.9 });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Json_detection_creates_an_alert_the_manager_can_see()
    {
        var (manager, cameraId) = await ManagerAndCameraAsync();
        var ai = _factory.CreateClient().WithApiKey();

        var response = await ai.PostAsJsonAsync("/api/Detections", new
        {
            cameraId, type = "PPE", confidence = 0.92, reason = "Missing vest", trackId = Interlocked.Increment(ref _nextTrackId)
        });

        response.EnsureSuccessStatusCode();
        var result = await response.ReadAsync<DetectionResult>();
        Assert.Equal("AlertCreated", result.Outcome);

        var alert = await manager.GetFromJsonAsync<AlertItem>($"/api/Alerts/{result.Id}", HttpClientExtensions.Json);
        Assert.Equal("Missing vest", alert!.Reason);
        Assert.Equal("New", alert.Status);
    }

    [Fact]
    public async Task Snapshot_is_stored_and_served_only_to_the_department()
    {
        var (manager, cameraId) = await ManagerAndCameraAsync();
        var ai = _factory.CreateClient().WithApiKey();

        var response = await ai.PostAsync("/api/Detections", Multipart(cameraId, 0.95, PngBytes));
        response.EnsureSuccessStatusCode();
        var result = await response.ReadAsync<DetectionResult>();
        var alert = await manager.GetFromJsonAsync<AlertItem>($"/api/Alerts/{result.Id}", HttpClientExtensions.Json);
        Assert.StartsWith("/api/Evidence/", alert!.EvidenceUrl);

        // The manager (header), and an <img src> with the token in the query string.
        var image = await manager.GetAsync(alert.EvidenceUrl);
        Assert.Equal(HttpStatusCode.OK, image.StatusCode);
        Assert.Equal("image/png", image.Content.Headers.ContentType?.MediaType);
        Assert.Equal(PngBytes, await image.Content.ReadAsByteArrayAsync());

        var token = manager.DefaultRequestHeaders.Authorization!.Parameter;
        var viaQuery = await _factory.CreateClient().GetAsync($"{alert.EvidenceUrl}?access_token={token}");
        Assert.Equal(HttpStatusCode.OK, viaQuery.StatusCode);

        // The owner only sees incident evidence, not alerts.
        var owner = _factory.CreateClient();
        owner.WithToken(await owner.LoginAsync(DemoUsers.Owner));
        Assert.Equal(HttpStatusCode.NotFound, (await owner.GetAsync(alert.EvidenceUrl)).StatusCode);
    }

    [Fact]
    public async Task Snapshot_that_is_not_an_image_is_415()
    {
        var (_, cameraId) = await ManagerAndCameraAsync();
        var ai = _factory.CreateClient().WithApiKey();

        var response = await ai.PostAsync("/api/Detections", Multipart(cameraId, 0.95, "not an image"u8.ToArray()));

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
    }

    [Fact]
    public async Task Snapshot_of_an_ignored_detection_is_not_kept()
    {
        var (_, cameraId) = await ManagerAndCameraAsync();
        var ai = _factory.CreateClient().WithApiKey();
        var before = CountEvidenceFiles();

        var response = await ai.PostAsync("/api/Detections", Multipart(cameraId, 0.10, PngBytes));   // below 0.7

        var result = await response.ReadAsync<DetectionResult>();
        Assert.Equal("IgnoredLowConfidence", result.Outcome);
        Assert.Equal(before, CountEvidenceFiles());
    }

    [Fact]
    public async Task Ai_engine_reads_its_camera_config()
    {
        var (_, cameraId) = await ManagerAndCameraAsync();
        var ai = _factory.CreateClient().WithApiKey();

        var config = await ai.GetFromJsonAsync<CameraConfig>($"/api/Detections/config/{cameraId}", HttpClientExtensions.Json);

        Assert.Equal(cameraId, config!.CameraId);
        Assert.Contains(config.Models, m => m.Type == "PPE" && m.IsEnabled);
    }

    [Fact]
    public async Task Ai_engine_lists_every_camera_it_should_watch()
    {
        var (manager, _) = await ManagerAndCameraAsync();
        var added = await manager.PostAsJsonAsync("/api/Cameras", new { name = "Fleet cam", location = "Gate F", streamUrl = "rtsp://admin:secret@10.0.0.40/stream1", models = new[] { new { type = "PPE" } } });
        var addedId = (await added.ReadAsync<HttpClientExtensions.CameraItem>()).Id;
        var removed = await manager.PostAsJsonAsync("/api/Cameras", new { name = "Fleet gone", location = "Gate G", streamUrl = "rtsp://10.0.0.41/stream1", models = new[] { new { type = "PPE" } } });
        var removedId = (await removed.ReadAsync<HttpClientExtensions.CameraItem>()).Id;
        await manager.DeleteAsync($"/api/Cameras/{removedId}");

        var cameras = await _factory.CreateClient().WithApiKey()
            .GetFromJsonAsync<List<FleetCamera>>("/api/Detections/cameras", HttpClientExtensions.Json);

        // A camera added in the dashboard is there at once, with the address the engine must open (password included).
        Assert.Contains(cameras!, c => c.CameraId == addedId && c.StreamUrl == "rtsp://admin:secret@10.0.0.40/stream1");
        Assert.DoesNotContain(cameras!, c => c.CameraId == removedId);
        // Every department: one engine watches the whole site.
        Assert.Contains(cameras!, c => c.Name == DemoUsers.Unit1PpeCamera && c.Models.Any(m => m.Type == "PPE" && m.IsEnabled));
        Assert.Contains(cameras!, c => c.Name == "U2-Cam 1");
    }

    [Fact]
    public async Task The_camera_list_needs_the_api_key()
    {
        var response = await _factory.CreateClient().GetAsync("/api/Detections/cameras");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private int CountEvidenceFiles()
        => Directory.Exists(_factory.EvidencePath)
            ? Directory.EnumerateFiles(_factory.EvidencePath, "*", SearchOption.AllDirectories).Count()
            : 0;

    private sealed record DetectionResult(string Outcome, int? Id);

    private sealed record AlertItem(int Id, string Status, string Reason, string? EvidenceUrl);

    private sealed record CameraConfig(int CameraId, List<ModelConfig> Models);

    private sealed record FleetCamera(int CameraId, string Name, string StreamUrl, List<ModelConfig> Models);

    private sealed record ModelConfig(string Type, bool IsEnabled, double ConfidenceThreshold);
}
