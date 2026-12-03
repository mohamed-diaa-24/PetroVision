using Microsoft.Extensions.DependencyInjection;
using PetroVision.API.IntegrationTests.Infrastructure;
using Swashbuckle.AspNetCore.Swagger;

namespace PetroVision.API.IntegrationTests.Endpoints;

public sealed class SwaggerTests : IClassFixture<PetroVisionApiFactory>
{
    private readonly PetroVisionApiFactory _factory;

    public SwaggerTests(PetroVisionApiFactory factory) => _factory = factory;

    // Regression: POST /api/Detections has a JSON and a multipart action on the same route,
    // which once made swagger.json fail with a 500.
    [Fact]
    public void Swagger_document_builds_and_lists_the_detections_endpoint()
    {
        var provider = _factory.Services.GetRequiredService<ISwaggerProvider>();

        var document = provider.GetSwagger("v1");

        Assert.Contains("/api/Detections", document.Paths.Keys);
        Assert.Contains("/api/Cameras/{id}/live", document.Paths.Keys);
    }
}
