using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using PetroVision.API.Services;
using PetroVision.BLL.Interfaces;

namespace PetroVision.API.Hubs;

// Server -> client only. Clients connect to /hubs/events with their JWT and never invoke methods.
// Manager/Agent join "dept-{department}", Owner joins "owners"; anything else is disconnected.
[Authorize]
public class EventsHub : Hub
{
    private static readonly object SessionKey = new();
    private readonly ILogger<EventsHub> _logger;
    private readonly OpenUserSessions _sessions;
    private readonly ISessionValidator _validator;

    public EventsHub(ILogger<EventsHub> logger, OpenUserSessions sessions, ISessionValidator validator)
    {
        _logger = logger;
        _sessions = sessions;
        _validator = validator;
    }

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

        if (role == "Manager" && int.TryParse(user?.FindFirst("sub")?.Value, out var userId))
        {
            Context.Items[SessionKey] = _sessions.Register(userId, Context.Abort);
            if (!await _validator.IsCurrentAsync(userId, user?.FindFirst("stamp")?.Value))
            {
                DisposeRegistration();
                Context.Abort();
                return;
            }
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, group);
        _logger.LogInformation("Realtime connection {ConnectionId} (user {UserId}, {Role}) joined {Group}",
            Context.ConnectionId, user!.FindFirst("sub")?.Value, role, group);

        await base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        DisposeRegistration();
        return base.OnDisconnectedAsync(exception);
    }

    private void DisposeRegistration()
    {
        if (Context.Items.Remove(SessionKey, out var registration) && registration is IDisposable disposable)
            disposable.Dispose();
    }
}
