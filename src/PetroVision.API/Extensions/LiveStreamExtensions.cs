using PetroVision.API.Services;

namespace PetroVision.API.Extensions;

public static class LiveStreamExtensions
{
    // HttpClient used to relay AI live streams: no timeout (the response never "ends"),
    // but a short connect timeout so a dead engine answers 502 quickly.
    public static IServiceCollection AddLiveStreamRelay(this IServiceCollection services)
    {
        services.AddHttpClient(LiveStream.HttpClientName, c => c.Timeout = Timeout.InfiniteTimeSpan)
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(5) });
        return services;
    }
}
