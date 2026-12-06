using System.Net;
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
