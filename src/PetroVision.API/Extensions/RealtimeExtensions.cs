using System.Text.Json.Serialization;
using PetroVision.API.Hubs;
using PetroVision.API.Services;
using PetroVision.BLL.Interfaces;

namespace PetroVision.API.Extensions;

public static class RealtimeExtensions
{
    public const string EventsHubPath = "/hubs/events";

    // The hub protocol has its own JSON options: without the converter, enums would arrive as numbers
    // while REST sends them as strings.
    public static IServiceCollection AddRealtime(this IServiceCollection services)
    {
        services.AddSignalR()
            .AddJsonProtocol(o => o.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
        services.AddSingleton<IEventNotifier, SignalREventNotifier>();
        services.AddSingleton<OpenUserSessions>();
        services.AddSingleton<IOpenSessionRevoker>(sp => sp.GetRequiredService<OpenUserSessions>());
        return services;
    }

    public static IEndpointRouteBuilder MapRealtime(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapHub<EventsHub>(EventsHubPath);
        return endpoints;
    }
}
