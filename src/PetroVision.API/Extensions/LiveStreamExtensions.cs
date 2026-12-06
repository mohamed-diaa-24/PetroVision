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

        // Snapshots for the live monitoring grid: a picture that takes longer than 3 s is not worth waiting for.
        services.AddHttpClient(EngineSnapshots.HttpClientName, c => c.Timeout = TimeSpan.FromSeconds(3));
        services.AddSingleton<EngineSnapshots>();
        return services;
    }
}
