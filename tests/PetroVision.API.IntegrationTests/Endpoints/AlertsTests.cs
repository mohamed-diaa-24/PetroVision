using System.Net;
using System.Net.Http.Json;
using PetroVision.API.IntegrationTests.Infrastructure;
using PetroVision.BLL.DTOs;
using PetroVision.DAL.Enums;

namespace PetroVision.API.IntegrationTests.Endpoints;

public sealed class AlertsTests(PetroVisionApiFactory factory) : IClassFixture<PetroVisionApiFactory>
{
    [Fact]
    public async Task Alert_register_filters_before_paging_and_owner_cannot_read_it()
    {
        var manager = factory.CreateClient();
        manager.WithToken(await manager.LoginAsync(DemoUsers.Manager));
        var camera = await manager.GetCameraIdAsync("Cam 2");
        var path = $"/api/Alerts/page?status=New&type=PPE&cameraId={camera}&page=50&pageSize=1";
        var page = await manager.GetFromJsonAsync<AlertPageDto>(path, HttpClientExtensions.Json);
        var row = Assert.Single(page!.Items);
        Assert.Equal(1, page.Page);
        Assert.Equal(1, page.TotalItems);
        Assert.Equal(camera, row.CameraId);
        Assert.Equal(AlertStatus.New, row.Status);

        var cutoff = Uri.EscapeDataString(row.CreatedAt.ToString("O"));
        var before = await manager.GetFromJsonAsync<AlertPageDto>($"{path}&before={cutoff}", HttpClientExtensions.Json);
        Assert.Empty(before!.Items);
        Assert.Equal(HttpStatusCode.BadRequest, (await manager.GetAsync("/api/Alerts/page?pageSize=51")).StatusCode);
        var owner = factory.CreateClient();
        owner.WithToken(await owner.LoginAsync(DemoUsers.Owner));
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync(path)).StatusCode);
    }
}
