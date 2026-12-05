using Microsoft.Extensions.Options;
using PetroVision.BLL.Interfaces;

namespace PetroVision.API.Services;

// Runs CameraHealthService every few seconds (see there for why).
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
        if (_options.OfflineAfterSeconds <= 0) return;

        var offlineAfter = TimeSpan.FromSeconds(_options.OfflineAfterSeconds);
        // Checking 3 times per window keeps the delay before "Offline" shows at most a third over the limit.
        var interval = TimeSpan.FromSeconds(Math.Max(5, _options.OfflineAfterSeconds / 3));

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = _scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<ICameraHealthService>()
                    .MarkSilentCamerasOfflineAsync(offlineAfter, stoppingToken);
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
