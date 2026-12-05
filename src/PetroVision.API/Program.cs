using PetroVision.API.Extensions;
using PetroVision.BLL;

var builder = WebApplication.CreateBuilder(args);

builder.UseInvariantCulture();

builder.Services
    .AddApiControllers()
    .AddSwaggerDocumentation()
    .AddBusinessLayer(builder.Configuration)
    .AddApiServices()
    .AddEmail(builder.Configuration)
    .AddEvidenceStorage(builder.Configuration)
    .AddCameraWatchdog(builder.Configuration)
    .AddLiveStreamRelay()
    .AddRealtime()
    .AddAppRateLimits()
    .AddJwtAuthentication(builder.Configuration)
    .AddAppAuthorization()
    .AddFrontendCors()
    .AddReverseProxySupport(builder.Configuration);

var app = builder.Build();

await app.UseApiPipelineAsync();
app.MapApiEndpoints();

app.Run();
