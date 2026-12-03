namespace PetroVision.API.Services;

public static class LiveStream
{
    // Named HttpClient that relays AI live streams (registered in LiveStreamExtensions.AddLiveStreamRelay).
    public const string HttpClientName = "ai-live-stream";
}
