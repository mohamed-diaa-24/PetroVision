using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using PetroVision.API.Extensions;
using PetroVision.API.Services;
using PetroVision.BLL.DTOs;
using PetroVision.BLL.Interfaces;
using PetroVision.BLL.Settings;

namespace PetroVision.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CamerasController : ControllerBase
{
    private readonly ICameraService _cameras;
    private readonly ILiveMonitoringService _live;
    private readonly IStreamProbe _probe;
    private readonly IHttpClientFactory _http;
    private readonly EngineSnapshots _snapshots;
    private readonly AiEngineSettings _engine;
    private readonly ILogger<CamerasController> _logger;

    public CamerasController(ICameraService cameras, ILiveMonitoringService live, IStreamProbe probe, IHttpClientFactory http,
        EngineSnapshots snapshots, IOptions<AiEngineSettings> engine, ILogger<CamerasController> logger)
    {
        _snapshots = snapshots;
        _engine = engine.Value;
        _cameras = cameras;
        _live = live;
        _probe = probe;
        _http = http;
        _logger = logger;
    }

    [HttpGet]
    [Authorize(Policy = Policies.Staff)]
    public async Task<ActionResult<List<CameraDto>>> GetAll() => Ok(await _cameras.GetAllAsync());

    [HttpGet("{id:int}")]
    [Authorize(Policy = Policies.Staff)]
    public async Task<ActionResult<CameraDto>> GetById(int id) => Ok(await _cameras.GetByIdAsync(id));

    // Live monitoring grid: one page of the department's cameras with what needs attention on each, and how
    // many cameras each filter tab holds. Filtered, counted and paged in the database.
    [HttpGet("live")]
    [Authorize(Policy = Policies.Staff)]
    public async Task<ActionResult<LiveCameraPageDto>> GetLivePage([FromQuery] LiveCameraQueryDto query)
        => Ok(await _live.GetPageAsync(query));

    // One camera on the live monitoring screen: its tile data and its latest alerts and incidents.
    [HttpGet("{id:int}/overview")]
    [Authorize(Policy = Policies.Staff)]
    public async Task<ActionResult<CameraOverviewDto>> GetOverview(int id) => Ok(await _live.GetOverviewAsync(id));

    // The camera's latest annotated picture (boxes already drawn), for the live monitoring grid. Kept one second
    // and shared by everyone watching, so the grid costs the AI engine one picture per camera per second at most.
    // <img src=".../api/Cameras/2/snapshot?access_token=...">
    [HttpGet("{id:int}/snapshot")]
    [Authorize(Policy = Policies.Staff)]
    public async Task<IActionResult> Snapshot(int id, CancellationToken ct)
    {
        await _live.EnsureVisibleAsync(id);    // 404 for other departments, before asking the engine anything
        var shot = await _snapshots.GetAsync(id, ct);
        if (shot.Jpeg is null)
            return Problem(statusCode: shot.Status, title: shot.Title, detail: shot.Detail);

        Response.Headers.CacheControl = "private, max-age=1";
        return File(shot.Jpeg, "image/jpeg");
    }

    // Live view: relays the AI engine's annotated MJPEG stream (boxes + PASS/VIOLATION already drawn).
    // The camera's own LiveStreamUrl if it has one, otherwise the engine's stream for it (AiEngine:Url).
    // The AI engine stays on the internal network; access is checked here (Manager/Agent, own department).
    // Use it directly as <img src=".../api/Cameras/2/live?access_token=...">.
    [HttpGet("{id:int}/live")]
    [Authorize(Policy = Policies.Staff)]
    public async Task Live(int id, [FromServices] OpenUserSessions sessions, [FromServices] ISessionValidator validator, CancellationToken ct)
    {
        var userId = int.Parse(User.FindFirst("sub")!.Value);
        var isManager = User.IsInRole("Manager");
        using var registration = isManager ? sessions.Register(userId, HttpContext.Abort) : null;
        if (isManager && !await validator.IsCurrentAsync(userId, User.FindFirst("stamp")?.Value))
        {
            Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        var camera = await _cameras.GetByIdAsync(id);   // 404 / 403 for other departments
        var source = !string.IsNullOrEmpty(camera.LiveStreamUrl) ? camera.LiveStreamUrl
            : _engine.IsConfigured ? _engine.CameraPath(id, "stream") + $"?fps={LiveStream.Fps}"
            : null;
        if (source is null)
        {
            await WriteProblemAsync(StatusCodes.Status404NotFound, "No live view", "This camera has no AI live stream configured.");
            return;
        }

        HttpResponseMessage upstream;
        try
        {
            upstream = await _http.CreateClient(LiveStream.HttpClientName)
                .GetAsync(source, HttpCompletionOption.ResponseHeadersRead, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "Live stream of camera {CameraId} is unreachable", id);
            await WriteProblemAsync(StatusCodes.Status502BadGateway, "AI engine unreachable", "The live stream could not be opened.");
            return;
        }

        using (upstream)
        {
            if (!upstream.IsSuccessStatusCode)
            {
                await WriteProblemAsync(StatusCodes.Status502BadGateway, "AI engine error", $"The AI engine answered {(int)upstream.StatusCode}.");
                return;
            }

            Response.ContentType = upstream.Content.Headers.ContentType?.ToString() ?? "multipart/x-mixed-replace; boundary=frame";
            Response.Headers.CacheControl = "no-store";
            HttpContext.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpResponseBodyFeature>()?.DisableBuffering();

            try
            {
                await using var body = await upstream.Content.ReadAsStreamAsync(ct);
                await body.CopyToAsync(Response.Body, ct);
            }
            catch (Exception ex) when (ex is OperationCanceledException or IOException or HttpRequestException)
            {
                // viewer closed the page, or the AI engine restarted: just end the stream
            }
        }
    }

    private Task WriteProblemAsync(int status, string title, string detail)
    {
        Response.StatusCode = status;
        return Response.WriteAsJsonAsync(new { status, title, detail });
    }

    [HttpPost]
    [Authorize(Policy = Policies.ManageCameras)]
    public async Task<ActionResult<CameraDto>> Create(CreateCameraDto dto)
    {
        var created = await _cameras.CreateAsync(dto);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    [Authorize(Policy = Policies.ManageCameras)]
    public async Task<ActionResult<CameraDto>> Update(int id, UpdateCameraDto dto)
        => Ok(await _cameras.UpdateAsync(id, dto));

    // Staff (not only ManageCameras): agents test the URL before sending a camera request.
    [HttpPost("test-connection")]
    [Authorize(Policy = Policies.Staff)]
    public async Task<ActionResult<ConnectionTestResultDto>> TestConnection(TestConnectionDto dto, CancellationToken ct)
        => Ok(await _probe.TestAsync(dto.StreamUrl, ct));

    [HttpPut("{id:int}/models")]
    [Authorize(Policy = Policies.EditModelSettings)]
    public async Task<ActionResult<CameraDto>> UpdateModels(int id, List<CameraModelDto> models)
        => Ok(await _cameras.UpdateModelsAsync(id, models));

    [HttpPatch("{id:int}/mute")]
    [Authorize(Policy = Policies.ManageCameras)]
    public async Task<ActionResult<CameraDto>> SetMute(int id, MuteCameraDto dto)
        => Ok(await _cameras.SetMuteAsync(id, dto));

    [HttpDelete("{id:int}")]
    [Authorize(Policy = Policies.ManageCameras)]
    public async Task<IActionResult> Delete(int id)
    {
        await _cameras.DeleteAsync(id);
        return NoContent();
    }
}
