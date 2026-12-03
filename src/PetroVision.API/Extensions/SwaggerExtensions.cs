using Microsoft.OpenApi.Models;

namespace PetroVision.API.Extensions;

public static class SwaggerExtensions
{
    public static IServiceCollection AddSwaggerDocumentation(this IServiceCollection services)
        => services.AddSwaggerGen(c =>
        {
            // POST /api/Detections has two actions on the same route (JSON, and multipart with a snapshot image).
            // Swagger needs one operation per route + verb, so it documents the JSON one; multipart still works.
            c.ResolveConflictingActions(apis =>
                apis.FirstOrDefault(a => a.SupportedRequestFormats.Any(f => f.MediaType == "application/json"))
                ?? apis.First());

            c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Name = "Authorization",
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header
            });

            c.AddSecurityRequirement(new OpenApiSecurityRequirement
            {
                {
                    new OpenApiSecurityScheme
                    {
                        Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
                    },
                    Array.Empty<string>()
                }
            });
        });
}
