using PetroVision.API.Middleware;
using PetroVision.BLL;

namespace PetroVision.API.Extensions;

public static class WebApplicationExtensions
{
    // Order matters: the real client IP is restored first (rate limiting needs it), errors are caught next,
    // then CORS / rate limiting run before authentication.
    public static async Task UseApiPipelineAsync(this WebApplication app)
    {
        app.UseForwardedHeaders();
        app.UseMiddleware<ExceptionHandlingMiddleware>();

        if (app.Environment.IsDevelopment())
        {
            app.UseSwagger();
            app.UseSwaggerUI();
            await app.Services.InitializeDatabaseAsync();   // migrations + demo seed data
        }

        app.UseHttpsRedirection();
        app.UseCors(CorsExtensions.FrontendPolicy);
        app.UseRateLimiter();
        app.UseAuthentication();
        app.UseAuthorization();
    }

    public static WebApplication MapApiEndpoints(this WebApplication app)
    {
        app.MapControllers();
        app.MapRealtime();
        return app;
    }
}
