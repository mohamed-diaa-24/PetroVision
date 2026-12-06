namespace PetroVision.API.Services;

public static class LiveStream
{
    // Named HttpClient that relays AI live streams (registered in LiveStreamExtensions.AddLiveStreamRelay).
    public const string HttpClientName = "ai-live-stream";

    // Frames per second asked from the AI engine for one camera's live view: smooth enough to follow
    // people, light enough for the API to relay to many viewers.
    public const int Fps = 12;
}
