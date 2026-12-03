using PetroVision.API.Extensions;
using PetroVision.BLL;

var builder = WebApplication.CreateBuilder(args);

builder.UseInvariantCulture();

builder.Services
    .AddApiControllers()
    .AddSwaggerDocumentation()
    .AddBusinessLayer(builder.Configuration)
    .AddApiServices()
    .AddEvidenceStorage(builder.Configuration)
    .AddLiveStreamRelay()
    .AddRealtime()
    .AddAppRateLimits()
    .AddJwtAuthentication(builder.Configuration)
    .AddAppAuthorization()
    .AddFrontendCors();

var app = builder.Build();

await app.UseApiPipelineAsync();
app.MapApiEndpoints();

app.Run();
