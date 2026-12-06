using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using PetroVision.BLL.Interfaces;
using PetroVision.BLL.Services;
using PetroVision.BLL.Settings;

namespace PetroVision.API.Extensions;

public static class JwtAuthenticationExtensions
{
    private const int MinimumKeyLength = 32;

    public static IServiceCollection AddJwtAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var jwt = configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>() ?? new JwtSettings();
        if (jwt.Key.Length < MinimumKeyLength)
            throw new InvalidOperationException(
                $"Jwt:Key must be at least {MinimumKeyLength} characters. Set it with user-secrets.");

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;
                options.TokenValidationParameters = CreateValidationParameters(jwt);
                options.Events = CreateEvents();
            });

        return services;
    }

    private static TokenValidationParameters CreateValidationParameters(JwtSettings jwt) => new()
    {
        ValidateIssuer = true,
        ValidIssuer = jwt.Issuer,
        ValidateAudience = true,
        ValidAudience = jwt.Audience,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromMinutes(1),
        NameClaimType = "name",
        RoleClaimType = "role"
    };

    // A valid signature is not enough: the account must still be active and the
    // token's security stamp must match (it changes on permission/status/password changes).
    private static JwtBearerEvents CreateEvents() => new()
    {
        // Browsers cannot send an Authorization header on WebSockets / Server-Sent Events or from
        // <img src>, so these clients pass the token as ?access_token=... It is accepted only for
        // the paths in QueryTokenPaths, never for the rest of the API.
        OnMessageReceived = ctx =>
        {
            var accessToken = ctx.Request.Query["access_token"];
            if (!string.IsNullOrEmpty(accessToken) && QueryTokenPaths.Allows(ctx.Request.Path))
                ctx.Token = accessToken;

            return Task.CompletedTask;
        },

        OnTokenValidated = async ctx =>
        {
            // A media token opens pictures and video only (TokenService.CreateMediaToken).
            if (ctx.Principal?.FindFirst(TokenService.ScopeClaim)?.Value == TokenService.MediaScope
                && !QueryTokenPaths.IsMedia(ctx.HttpContext.Request.Path))
            {
                ctx.Fail("This token only opens pictures and video.");
                return;
            }

            var validator = ctx.HttpContext.RequestServices.GetRequiredService<ISessionValidator>();
            var sub = ctx.Principal?.FindFirst("sub")?.Value;
            var stamp = ctx.Principal?.FindFirst("stamp")?.Value;

            if (!int.TryParse(sub, out var userId) || !await validator.ValidateAsync(userId, stamp))
                ctx.Fail("Session is no longer valid. Please log in again.");
        }
    };
}
