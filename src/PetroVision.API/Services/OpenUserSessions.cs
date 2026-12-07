using System.Collections.Concurrent;
using PetroVision.BLL.Interfaces;

namespace PetroVision.API.Services;

// Long-lived connections have already passed JWT validation. Stop them when a manager's access changes.
public sealed class OpenUserSessions : IOpenSessionRevoker
{
    private readonly ConcurrentDictionary<Guid, (int UserId, Action Abort)> _connections = new();

    public IDisposable Register(int userId, Action abort)
    {
        var id = Guid.NewGuid();
        _connections[id] = (userId, abort);
        return new Registration(_connections, id);
    }

    public void Revoke(int userId)
    {
        foreach (var (id, connection) in _connections)
        {
            if (connection.UserId != userId || !_connections.TryRemove(id, out _)) continue;
            try { connection.Abort(); }
            catch (ObjectDisposedException) { /* The connection already ended. */ }
        }
    }

    private sealed class Registration(ConcurrentDictionary<Guid, (int UserId, Action Abort)> connections, Guid id)
        : IDisposable
    {
        public void Dispose() => connections.TryRemove(id, out _);
    }
}
