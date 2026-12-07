using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using PetroVision.API.IntegrationTests.Infrastructure;
using PetroVision.BLL.DTOs;
using PetroVision.DAL.Context;
using PetroVision.DAL.Entities;
using PetroVision.DAL.Enums;

namespace PetroVision.API.IntegrationTests.Endpoints;

public sealed class AnalyticsTests(PetroVisionApiFactory factory) : IClassFixture<PetroVisionApiFactory>
{
    [Fact]
    public async Task Reports_reconcile_smoke_and_other_categories_and_limit_scope()
    {
        var manager = factory.CreateClient();
        manager.WithToken(await manager.LoginAsync(DemoUsers.Manager));
        var cameraId = await manager.GetCameraIdAsync(DemoUsers.Unit1PpeCamera);
        var now = DateTime.UtcNow;
        await using (var services = factory.Services.CreateAsyncScope())
        {
            var db = services.ServiceProvider.GetRequiredService<PetroVisionDbContext>();
            db.Incidents.AddRange(
                new Incident { CameraId = cameraId, Type = IncidentType.Smoke, CreatedAt = now.AddMinutes(-5) },
                new Incident { CameraId = cameraId, Type = IncidentType.Other, CreatedAt = now.AddMinutes(-4) },
                new Incident { CameraId = cameraId, Type = IncidentType.Other, CreatedAt = now.AddDays(1) });
            await db.SaveChangesAsync();
        }

        var overview = await manager.GetFromJsonAsync<AnalyticsDto>("/api/Analytics?days=7&departmentId=4", HttpClientExtensions.Json);
        Assert.NotNull(overview);
        Assert.Equal(7, overview.EventsPerDay.Count);
        Assert.Equal(overview.Incidents, overview.EventsPerDay.Sum(row => row.Incidents));
        Assert.Equal(overview.Warnings + overview.Incidents, overview.Categories.Sum(row => row.Count));
        Assert.Equal(1, Assert.Single(overview.Categories, c => c.Type == "Smoke").Count);
        Assert.Equal(1, Assert.Single(overview.Categories, c => c.Type == "Other").Count);
        Assert.Equal(HttpStatusCode.BadRequest, (await manager.GetAsync("/api/Analytics?days=91")).StatusCode);

        var owner = factory.CreateClient();
        owner.WithToken(await owner.LoginAsync(DemoUsers.Owner));
        var empty = await owner.GetFromJsonAsync<AnalyticsDto>("/api/Analytics?days=7&departmentId=4", HttpClientExtensions.Json);
        Assert.Empty(empty!.Categories);
        Assert.Null(empty.AvgAcknowledgeSeconds);

        var agent = factory.CreateClient();
        agent.WithToken(await agent.LoginAsync(DemoUsers.Agent));
        Assert.Equal(HttpStatusCode.Forbidden, (await agent.GetAsync("/api/Analytics")).StatusCode);
    }
}
