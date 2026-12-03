using System.Text.Json.Serialization;

namespace PetroVision.API.Extensions;

public static class ControllerExtensions
{
    // Enums travel as strings ("PPE", "High") in every JSON response and request body.
    public static IServiceCollection AddApiControllers(this IServiceCollection services)
    {
        services.AddControllers()
            .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
        services.AddEndpointsApiExplorer();
        return services;
    }
}
