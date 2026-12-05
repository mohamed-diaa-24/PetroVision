using PetroVision.API.Services;

namespace PetroVision.API.Extensions;

public static class CameraHealthExtensions
{
    // Marks cameras Offline when the AI engine stops reporting them (CameraHealth:OfflineAfterSeconds).
    public static IServiceCollection AddCameraWatchdog(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<CameraHealthOptions>(configuration.GetSection(CameraHealthOptions.SectionName));
        services.AddHostedService<CameraWatchdogService>();
        return services;
    }
}
