using PetroVision.API.Filters;

namespace PetroVision.API.Extensions;

public static class ApiServicesExtensions
{
    // Services the API layer provides to the business layer (current user) and its own filters. E-mail: EmailExtensions.
    public static IServiceCollection AddApiServices(this IServiceCollection services)
    {
        services.AddCurrentUser();
        services.AddScoped<ApiKeyAuthFilter>();
        return services;
    }
}
