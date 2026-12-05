using Microsoft.Extensions.Options;
using PetroVision.BLL.Interfaces;

namespace PetroVision.API.Services;

// Runs CameraHealthService every few seconds: cameras the AI engine stopped reporting go Offline,
// and mutes whose time is up end (see there for why).
public class CameraWatchdogService : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly CameraHealthOptions _options;
    private readonly ILogger<CameraWatchdogService> _logger;
    private readonly TimeProvider _time;

    public CameraWatchdogService(IServiceScopeFactory scopes, IOptions<CameraHealthOptions> options,
        ILogger<CameraWatchdogService> logger, TimeProvider time)
    {
        _scopes = scopes;
        _options = options.Value;
        _logger = logger;
        _time = time;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Offline detection can be turned off (OfflineAfterSeconds = 0); ending mutes on time cannot.
        var offlineAfter = _options.OfflineAfterSeconds > 0 ? TimeSpan.FromSeconds(_options.OfflineAfterSeconds) : (TimeSpan?)null;
        // Checking 3 times per window keeps the delay before "Offline" shows at most a third over the limit.
        var interval = TimeSpan.FromSeconds(Math.Clamp(_options.OfflineAfterSeconds / 3, 5, 15));

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = _scopes.CreateAsyncScope();
                var health = scope.ServiceProvider.GetRequiredService<ICameraHealthService>();
                if (offlineAfter is { } limit) await health.MarkSilentCamerasOfflineAsync(limit, stoppingToken);
                await health.EndExpiredMutesAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Camera health check failed");
            }

            await Task.Delay(interval, _time, stoppingToken);
        }
    }
}
