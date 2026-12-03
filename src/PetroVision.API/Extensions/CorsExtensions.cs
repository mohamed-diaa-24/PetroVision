namespace PetroVision.API.Extensions;

public static class CorsExtensions
{
    public const string FrontendPolicy = "Frontend";

    // The frontend pages are opened from disk / another port during development, so any origin may call the API.
    // The API uses bearer tokens (no cookies), so AllowCredentials is not needed.
    public static IServiceCollection AddFrontendCors(this IServiceCollection services)
        => services.AddCors(o => o.AddPolicy(FrontendPolicy, p => p.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));
}
