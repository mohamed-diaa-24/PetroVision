using Microsoft.Extensions.Options;

namespace PetroVision.API.Services;

// Deletes snapshot folders older than Evidence:RetentionDays (checked every 6 hours).
// The alert/incident rows stay; their evidence link then answers 404.
public class EvidenceCleanupService : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(6);

    private readonly LocalEvidenceStorage _storage;
    private readonly EvidenceOptions _options;
    private readonly ILogger<EvidenceCleanupService> _logger;
    private readonly TimeProvider _time;

    public EvidenceCleanupService(LocalEvidenceStorage storage, IOptions<EvidenceOptions> options,
        ILogger<EvidenceCleanupService> logger, TimeProvider time)
    {
        _storage = storage;
        _options = options.Value;
        _logger = logger;
        _time = time;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (_options.RetentionDays <= 0) return;

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                DeleteExpiredFolders();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Evidence retention run failed");
            }

            await Task.Delay(Interval, _time, stoppingToken);
        }
    }

    // One retention pass: deletes day folders older than RetentionDays. Returns how many were deleted.
    public int DeleteExpiredFolders()
    {
        var oldestKept = _time.GetUtcNow().UtcDateTime.Date.AddDays(-_options.RetentionDays).ToString("yyyyMMdd");
        var deleted = 0;

        foreach (var folder in Directory.EnumerateDirectories(_storage.Root))
        {
            var day = Path.GetFileName(folder);
            if (day.Length == 8 && day.All(char.IsAsciiDigit) && string.CompareOrdinal(day, oldestKept) < 0)
            {
                Directory.Delete(folder, recursive: true);
                deleted++;
                _logger.LogInformation("Evidence retention: deleted {Day}", day);
            }
        }

        return deleted;
    }
}
