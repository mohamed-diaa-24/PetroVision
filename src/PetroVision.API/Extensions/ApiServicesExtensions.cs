using PetroVision.API.Filters;
using PetroVision.API.Services;
using PetroVision.BLL.Interfaces;

namespace PetroVision.API.Extensions;

public static class ApiServicesExtensions
{
    // Services the API layer provides to the business layer (current user, e-mail) and its own filters.
    public static IServiceCollection AddApiServices(this IServiceCollection services)
    {
        services.AddCurrentUser();
        services.AddScoped<ApiKeyAuthFilter>();
        services.AddSingleton<IEmailSender, LoggingEmailSender>();
        return services;
    }
}
