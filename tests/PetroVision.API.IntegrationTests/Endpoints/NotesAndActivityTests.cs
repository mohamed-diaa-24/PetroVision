using System.Net;
using System.Net.Http.Json;
using PetroVision.API.IntegrationTests.Infrastructure;
using PetroVision.BLL.DTOs;

namespace PetroVision.API.IntegrationTests.Endpoints;

public sealed class NotesAndActivityTests(PetroVisionApiFactory factory) : IClassFixture<PetroVisionApiFactory>
{
    [Fact]
    public async Task Notes_have_shared_read_receipts_and_appear_in_activity()
    {
        var manager = factory.CreateClient();
        manager.WithToken(await manager.LoginAsync(DemoUsers.Manager));
        var agent = factory.CreateClient();
        agent.WithToken(await agent.LoginAsync(("mona@petrovision.com", "Agent@123")));

        var posted = await manager.PostAsJsonAsync("/api/Announcements", new { title = "Shift briefing", message = "Check the gate.", isPinned = true });
        posted.EnsureSuccessStatusCode();
        var announcement = await posted.ReadAsync<AnnouncementDto>();
        var seen = await agent.PostAsync($"/api/Announcements/{announcement.Id}/seen", null);
        seen.EnsureSuccessStatusCode();
        Assert.True((await seen.ReadAsync<AnnouncementDto>()).SeenByMe);
        var seenAgain = await agent.PostAsync($"/api/Announcements/{announcement.Id}/seen", null);
        Assert.Equal(2, (await seenAgain.ReadAsync<AnnouncementDto>()).SeenCount);
        Assert.Equal(HttpStatusCode.Forbidden, (await agent.PostAsJsonAsync("/api/Announcements",
            new { title = "Restricted", message = "Publication requires permission." })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await agent.GetAsync("/api/Activity/team")).StatusCode);

        var handover = await manager.PostAsJsonAsync("/api/Handovers", new { title = "Next shift", details = "Check the yard." });
        handover.EnsureSuccessStatusCode();
        var note = await handover.ReadAsync<HandoverNoteDto>();
        var read = await agent.PostAsync($"/api/Handovers/{note.Id}/read", null);
        Assert.True((await read.ReadAsync<HandoverNoteDto>()).ReadByMe);

        var actors = await manager.GetFromJsonAsync<List<ActivityActorDto>>("/api/Activity/team/actors", HttpClientExtensions.Json);
        Assert.Contains(actors!, actor => actor.Id == note.AuthorId);
        var path = $"/api/Activity/team?action=HandoverCreated&userId={note.AuthorId}&take=1";
        var rows = await manager.GetFromJsonAsync<List<AuditLogDto>>(path, HttpClientExtensions.Json);
        Assert.Equal(note.Id, Assert.Single(rows!).EntityId);
        var older = await manager.GetFromJsonAsync<List<AuditLogDto>>(path + "&page=2", HttpClientExtensions.Json);
        Assert.DoesNotContain(older!, row => row.EntityId == note.Id);
    }

    [Fact]
    public async Task Retrying_a_chat_send_returns_the_same_message()
    {
        var manager = factory.CreateClient();
        manager.WithToken(await manager.LoginAsync(DemoUsers.Manager));
        var body = new { clientId = Guid.NewGuid(), message = "Test shift message." };
        var sent = await manager.PostAsJsonAsync("/api/TeamChat", body);
        sent.EnsureSuccessStatusCode();
        var retry = await manager.PostAsJsonAsync("/api/TeamChat", body);
        Assert.Equal((await sent.ReadAsync<TeamMessageDto>()).Id, (await retry.ReadAsync<TeamMessageDto>()).Id);
        var agent = factory.CreateClient();
        agent.WithToken(await agent.LoginAsync(DemoUsers.Agent));
        var messages = await agent.GetFromJsonAsync<List<TeamMessageDto>>("/api/TeamChat", HttpClientExtensions.Json);
        Assert.Single(messages!, message => message.Message == body.message);
        var owner = factory.CreateClient();
        owner.WithToken(await owner.LoginAsync(DemoUsers.Owner));
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync("/api/TeamChat")).StatusCode);
    }
}
