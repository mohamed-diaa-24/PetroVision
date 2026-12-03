using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using PetroVision.API.Services;

namespace PetroVision.API.IntegrationTests.Unit;

public sealed class EvidenceStorageTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "petrovision-tests", Guid.NewGuid().ToString("N"));
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.Zero));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    private LocalEvidenceStorage Storage(int retentionDays = 30)
        => new(Options.Create(new EvidenceOptions { Path = _root, RetentionDays = retentionDays }), new TestEnvironment(), _time);

    [Fact]
    public async Task Snapshot_is_saved_in_todays_folder_and_can_be_read_back()
    {
        var storage = Storage();

        var url = await storage.SaveAsync(new MemoryStream([1, 2, 3]), "jpg", cameraId: 5);

        Assert.StartsWith("/api/Evidence/20261201/cam5-", url);
        var parts = url["/api/Evidence/".Length..].Split('/');
        await using var stream = storage.OpenRead(parts[0], parts[1]);
        Assert.NotNull(stream);
    }

    [Theory]
    [InlineData("20261201", "../../secret.txt")]
    [InlineData("..", "cam1-0123456789abcdef0123456789abcdef.png")]
    [InlineData("20261201", "cam1-0123456789abcdef0123456789abcdef.exe")]
    [InlineData("2026-12-01", "cam1-0123456789abcdef0123456789abcdef.png")]
    public void Names_the_storage_did_not_create_are_refused(string day, string file)
    {
        Assert.False(LocalEvidenceStorage.IsValid(day, file));
        Assert.Null(Storage().OpenRead(day, file));
    }

    [Fact]
    public void Retention_deletes_only_day_folders_older_than_the_limit()
    {
        var storage = Storage(retentionDays: 30);   // today 2026-12-01 -> keep 2026-11-01 and later
        foreach (var name in new[] { "20261030", "20261031", "20261101", "20261130", "notes" })
            Directory.CreateDirectory(Path.Combine(_root, name));

        var cleanup = new EvidenceCleanupService(storage,
            Options.Create(new EvidenceOptions { Path = _root, RetentionDays = 30 }),
            NullLogger<EvidenceCleanupService>.Instance, _time);

        var deleted = cleanup.DeleteExpiredFolders();

        Assert.Equal(2, deleted);
        Assert.Equal(new[] { "20261101", "20261130", "notes" },
            Directory.EnumerateDirectories(_root).Select(d => Path.GetFileName(d)).Order().ToArray());
    }

    private sealed class TestEnvironment : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "PetroVision.API";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = Path.GetTempPath();
        public string EnvironmentName { get; set; } = "Testing";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = Path.GetTempPath();
    }
}
