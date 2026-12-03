using PetroVision.API.Services;
using PetroVision.BLL.Interfaces;

namespace PetroVision.API.Extensions;

public static class EvidenceExtensions
{
    // Detection snapshots: stored on disk, served by EvidenceController, deleted after the retention period.
    public static IServiceCollection AddEvidenceStorage(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<EvidenceOptions>(configuration.GetSection(EvidenceOptions.SectionName));
        services.AddSingleton<LocalEvidenceStorage>();
        services.AddSingleton<IEvidenceStorage>(sp => sp.GetRequiredService<LocalEvidenceStorage>());
        services.AddHostedService<EvidenceCleanupService>();
        return services;
    }
}
