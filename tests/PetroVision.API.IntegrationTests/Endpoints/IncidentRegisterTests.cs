using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using PetroVision.API.IntegrationTests.Infrastructure;
using PetroVision.BLL.DTOs;
using PetroVision.DAL.Enums;

namespace PetroVision.API.IntegrationTests.Endpoints;

public sealed class IncidentRegisterTests(PetroVisionApiFactory factory) : IClassFixture<PetroVisionApiFactory>
{
    [Fact]
    public async Task Staff_can_register_and_resolve_an_incident_and_the_owner_can_follow_it()
    {
        var manager = factory.CreateClient();
        manager.WithToken(await manager.LoginAsync(DemoUsers.Manager));
        var cameraId = await manager.GetCameraIdAsync(DemoUsers.Unit1PpeCamera);
        var created = await manager.PostAsJsonAsync("/api/Incidents", new { cameraId, type = "Other", note = "Operator report" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var incident = await created.ReadAsync<IncidentDto>();
        var path = $"/api/Incidents/{incident.Id}";
        var owner = factory.CreateClient();
        owner.WithToken(await owner.LoginAsync(DemoUsers.Owner));
        var open = await owner.GetFromJsonAsync<IncidentPageDto>("/api/Incidents/page?status=Active&type=Other&pageSize=1", HttpClientExtensions.Json);
        Assert.Equal(incident.Id, Assert.Single(open!.Items).Id);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.PostAsync($"{path}/acknowledge", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await manager.PostAsync($"{path}/acknowledge", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await manager.PostAsync($"{path}/acknowledge", null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await manager.PostAsJsonAsync($"{path}/close", new { note = " " })).StatusCode);
        var assignees = await manager.GetFromJsonAsync<List<AssigneeDto>>("/api/Incidents/assignees", HttpClientExtensions.Json);
        var agent = assignees!.First(person => person.Role == "Agent");
        var reassigned = await manager.PostAsJsonAsync($"{path}/reassign", new { assigneeId = agent.Id });
        var assignment = await reassigned.ReadAsync<IncidentDto>();
        Assert.Equal(agent.Id, assignment.HandlerId);
        Assert.NotNull(assignment.ChangedById);
        Assert.NotEqual(assignment.HandlerId, assignment.ChangedById);
        Assert.Equal(AuditAction.IncidentReassigned, assignment.Change);
        var closed = await manager.PostAsJsonAsync($"{path}/close", new { note = "Area checked" });
        Assert.Equal(IncidentStatus.Closed, (await closed.ReadAsync<IncidentDto>()).Status);
        var final = await owner.GetFromJsonAsync<IncidentDto>(path, HttpClientExtensions.Json);
        Assert.Equal("Area checked", final!.Note);
        Assert.Equal("Operator report", final.ReportNote);
        Assert.NotNull(final.ClosedAt);
        var after = await manager.GetFromJsonAsync<IncidentPageDto>("/api/Incidents/page?status=Active&type=Other", HttpClientExtensions.Json);
        Assert.DoesNotContain(after!.Items, row => row.Id == incident.Id);
    }

    [Theory]
    [InlineData("U4-Cam 1", "Fire", false)]
    [InlineData("Cam 2", "Fall", true)]
    public async Task Ai_incident_and_snapshot_follow_the_same_department_scope(string camera, string type, bool local)
    {
        var ai = factory.CreateClient().WithApiKey();
        var cameras = await ai.GetFromJsonAsync<List<AiCameraConfigDto>>("/api/Detections/cameras", HttpClientExtensions.Json);
        var cameraId = cameras!.Single(item => item.Name == camera).CameraId;
        byte[] png = [0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a];
        var image = new ByteArrayContent(png);
        image.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        using var detection = new MultipartFormDataContent
        {
            { new StringContent(cameraId.ToString()), "cameraId" },
            { new StringContent(type), "type" },
            { new StringContent("0.96"), "confidence" },
            { image, "snapshot", "frame.png" }
        };
        var response = await ai.PostAsync("/api/Detections", detection);
        response.EnsureSuccessStatusCode();
        var result = await response.ReadAsync<DetectionResultDto>();
        Assert.Equal(DetectionOutcome.IncidentCreated, result.Outcome);

        var owner = factory.CreateClient();
        owner.WithToken(await owner.LoginAsync(DemoUsers.Owner));
        var list = $"/api/Incidents/page?status=Active&type={type}";
        var global = await owner.GetFromJsonAsync<IncidentPageDto>(list, HttpClientExtensions.Json);
        var row = Assert.Single(global!.Items, item => item.Id == result.Id);
        Assert.Equal(cameraId, row.CameraId);
        Assert.Equal(0.96, row.Confidence);
        var token = await (await owner.PostAsync("/api/Auth/media-token", null)).ReadAsync<MediaTokenDto>();
        var media = factory.CreateClient();
        Assert.Equal(png, await media.GetByteArrayAsync($"{row.EvidenceUrl}?access_token={Uri.EscapeDataString(token.Token)}"));

        var staff = factory.CreateClient();
        staff.WithToken(await staff.LoginAsync(DemoUsers.Manager));
        var department = await staff.GetFromJsonAsync<IncidentPageDto>(list, HttpClientExtensions.Json);
        Assert.Equal(local, department!.Items.Any(item => item.Id == result.Id));
        Assert.Equal(local ? HttpStatusCode.OK : HttpStatusCode.NotFound,
            (await staff.GetAsync($"/api/Incidents/{result.Id}")).StatusCode);
        Assert.Equal(local ? HttpStatusCode.OK : HttpStatusCode.NotFound, (await staff.GetAsync(row.EvidenceUrl)).StatusCode);
    }

    [Theory]
    [InlineData("page=0")]
    [InlineData("pageSize=51")]
    [InlineData("status=Unknown")]
    public async Task Invalid_register_query_is_rejected(string query)
    {
        var staff = factory.CreateClient();
        staff.WithToken(await staff.LoginAsync(DemoUsers.Manager));
        Assert.Equal(HttpStatusCode.BadRequest, (await staff.GetAsync($"/api/Incidents/page?{query}")).StatusCode);
    }
}
