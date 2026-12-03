using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace PetroVision.API.Hubs;

// Server -> client only. Clients connect to /hubs/events with their JWT and never invoke methods.
// Manager/Agent join "dept-{department}", Owner joins "owners"; anything else is disconnected.
[Authorize]
public class EventsHub : Hub
{
    private readonly ILogger<EventsHub> _logger;

    public EventsHub(ILogger<EventsHub> logger) => _logger = logger;

    public override async Task OnConnectedAsync()
    {
        var user = Context.User;
        var role = user?.FindFirst("role")?.Value;
        var group = role switch
        {
            "Manager" or "Agent" when int.TryParse(user!.FindFirst("department")?.Value, out var departmentId)
                => EventGroups.Department(departmentId),
            "Owner" => EventGroups.Owners,
            _ => null
        };

        if (group is null)
        {
            _logger.LogWarning("Realtime connection {ConnectionId} rejected (role: {Role})", Context.ConnectionId, role ?? "none");
            Context.Abort();
            return;
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, group);
        _logger.LogInformation("Realtime connection {ConnectionId} (user {UserId}, {Role}) joined {Group}",
            Context.ConnectionId, user!.FindFirst("sub")?.Value, role, group);

        await base.OnConnectedAsync();
    }
}
