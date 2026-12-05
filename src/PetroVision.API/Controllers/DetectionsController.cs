using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using PetroVision.API.Filters;
using PetroVision.API.Services;
using PetroVision.BLL.DTOs;
using PetroVision.BLL.Interfaces;

namespace PetroVision.API.Controllers;

// Called by the AI service only (X-Api-Key header), not by dashboard users.
[ApiController]
[ServiceFilter(typeof(ApiKeyAuthFilter))]
[Route("api/[controller]")]
public class DetectionsController : ControllerBase
{
    private readonly IDetectionService _detections;
    private readonly IEvidenceStorage _evidence;
    private readonly EvidenceOptions _evidenceOptions;

    public DetectionsController(IDetectionService detections, IEvidenceStorage evidence, IOptions<EvidenceOptions> evidenceOptions)
    {
        _detections = detections;
        _evidence = evidence;
        _evidenceOptions = evidenceOptions.Value;
    }

    // JSON body (no image, or an evidenceUrl hosted elsewhere)
    [HttpPost]
    [Consumes("application/json")]
    public async Task<ActionResult<DetectionResultDto>> Post([FromBody] DetectionDto dto)
        => Ok(await _detections.ProcessAsync(dto));

    // multipart/form-data: the same fields as form values + the snapshot image in "snapshot".
    // The image is kept only when the detection created an alert or incident.
    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<ActionResult<DetectionResultDto>> PostWithSnapshot([FromForm] DetectionDto dto, IFormFile? snapshot,
        CancellationToken ct)
    {
        if (snapshot is not null && snapshot.Length > 0)
        {
            if (snapshot.Length > _evidenceOptions.MaxBytes)
                return Problem(statusCode: StatusCodes.Status413PayloadTooLarge, title: "Snapshot too large",
                    detail: $"The snapshot must be at most {_evidenceOptions.MaxBytes / (1024 * 1024)} MB.");

            await using var content = snapshot.OpenReadStream();
            var extension = await SniffImageAsync(content, ct);
            if (extension is null)
                return Problem(statusCode: StatusCodes.Status415UnsupportedMediaType, title: "Unsupported snapshot",
                    detail: "The snapshot must be a JPEG or PNG image.");

            content.Position = 0;
            dto.EvidenceUrl = await _evidence.SaveAsync(content, extension, dto.CameraId, ct);
        }

        DetectionResultDto result;
        try
        {
            result = await _detections.ProcessAsync(dto);
        }
        catch
        {
            if (snapshot is not null && dto.EvidenceUrl is not null) _evidence.Delete(dto.EvidenceUrl);
            throw;
        }

        // Ignored detection (disabled model, low confidence, duplicate): don't keep its image.
        if (dto.EvidenceUrl is not null && snapshot is not null
            && result.Outcome is not (DetectionOutcome.AlertCreated or DetectionOutcome.IncidentCreated))
            _evidence.Delete(dto.EvidenceUrl);

        return Ok(result);
    }

    // Polled by the AI engine (about every 15 s): the cameras to watch, with their stream address (full,
    // password included: the engine opens it), enabled models and thresholds. A camera added, edited or
    // removed in the dashboard is picked up from here.
    [HttpGet("cameras")]
    public async Task<ActionResult<List<AiCameraConfigDto>>> GetCameras()
        => Ok(await _detections.GetAllCameraConfigsAsync());

    // One camera (engines that watch a single camera).
    [HttpGet("config/{cameraId:int}")]
    public async Task<ActionResult<AiCameraConfigDto>> GetConfig(int cameraId)
        => Ok(await _detections.GetCameraConfigAsync(cameraId));

    [HttpPost("heartbeat")]
    public async Task<IActionResult> Heartbeat(HeartbeatDto dto)
    {
        await _detections.HeartbeatAsync(dto);
        return NoContent();
    }

    // Trust the bytes, not the file name or the Content-Type header.
    private static async Task<string?> SniffImageAsync(Stream stream, CancellationToken ct)
    {
        var header = new byte[8];
        var read = await stream.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, ct);
        if (read >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF) return "jpg";
        if (read >= 8 && header.AsSpan().SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })) return "png";
        return null;
    }
}
