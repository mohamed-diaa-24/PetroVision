namespace PetroVision.BLL.Settings;

// Where the API reaches the AI engine (docker compose: http://ai-engine:8000). With it set, every camera has a
// live view and snapshots without any per-camera setting; a camera's own LiveStreamUrl still wins for its video.
public class AiEngineSettings
{
    public const string SectionName = "AiEngine";

    public string Url { get; set; } = string.Empty;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(Url);

    public string CameraPath(int cameraId, string what) => $"{Url.TrimEnd('/')}/api/v1/cameras/{cameraId}/{what}";
}
