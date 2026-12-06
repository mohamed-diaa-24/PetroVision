using System.Collections.Concurrent;
using Microsoft.Extensions.Options;
using PetroVision.BLL.Settings;

namespace PetroVision.API.Services;

public sealed record EngineSnapshot(byte[]? Jpeg, int Status, string? Title = null, string? Detail = null);

// The latest annotated picture of each camera, fetched from the AI engine and kept for one second.
// However many people watch the live monitoring grid, the engine is asked at most once per camera per
// second, and requests arriving together for the same camera share one fetch.
public sealed class EngineSnapshots
{
    public const string HttpClientName = "ai-engine";
    public static readonly TimeSpan FreshFor = TimeSpan.FromSeconds(1);

    private readonly IHttpClientFactory _http;
    private readonly AiEngineSettings _engine;
    private readonly TimeProvider _time;
    private readonly ILogger<EngineSnapshots> _logger;
    private readonly ConcurrentDictionary<int, (DateTimeOffset At, EngineSnapshot Shot)> _cache = new();
    private readonly ConcurrentDictionary<int, Lazy<Task<EngineSnapshot>>> _inflight = new();

    public EngineSnapshots(IHttpClientFactory http, IOptions<AiEngineSettings> engine, TimeProvider time, ILogger<EngineSnapshots> logger)
    {
        _http = http;
        _engine = engine.Value;
        _time = time;
        _logger = logger;
    }

    public async Task<EngineSnapshot> GetAsync(int cameraId, CancellationToken ct)
    {
        if (!_engine.IsConfigured)
            return new(null, StatusCodes.Status404NotFound, "No live view", "The AI engine address (AiEngine:Url) is not set.");

        if (_cache.TryGetValue(cameraId, out var hit) && _time.GetUtcNow() - hit.At < FreshFor)
            return hit.Shot;

        var fetch = _inflight.GetOrAdd(cameraId, id => new Lazy<Task<EngineSnapshot>>(() => FetchAsync(id)));
        try
        {
            return await fetch.Value.WaitAsync(ct);    // a viewer who leaves does not cancel the fetch for the others
        }
        finally
        {
            _inflight.TryRemove(new KeyValuePair<int, Lazy<Task<EngineSnapshot>>>(cameraId, fetch));
        }
    }

    private async Task<EngineSnapshot> FetchAsync(int cameraId)
    {
        EngineSnapshot shot;
        try
        {
            using var response = await _http.CreateClient(HttpClientName).GetAsync(_engine.CameraPath(cameraId, "snapshot"));
            shot = response.IsSuccessStatusCode
                ? new(await response.Content.ReadAsByteArrayAsync(), StatusCodes.Status200OK)
                : response.StatusCode == System.Net.HttpStatusCode.NotFound
                    ? new(null, StatusCodes.Status404NotFound, "No picture yet",
                        "The AI engine has no picture from this camera yet: it is offline or was just added.")
                    : new(null, StatusCodes.Status502BadGateway, "AI engine error", $"The AI engine answered {(int)response.StatusCode}.");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            _logger.LogWarning("Snapshot of camera {CameraId}: AI engine unreachable ({Error})", cameraId, ex.Message);
            shot = new(null, StatusCodes.Status502BadGateway, "AI engine unreachable", "The AI engine did not answer.");
        }

        _cache[cameraId] = (_time.GetUtcNow(), shot);     // failures too: a dead engine is not asked again every request
        return shot;
    }
}
