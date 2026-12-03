using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using PetroVision.BLL.Interfaces;

namespace PetroVision.API.Services;

// Snapshots on the local disk: {Evidence:Path}/{yyyyMMdd}/cam{id}-{guid}.{jpg|png}
public partial class LocalEvidenceStorage : IEvidenceStorage
{
    public const string UrlPrefix = "/api/Evidence/";

    private readonly string _root;
    private readonly TimeProvider _time;

    public LocalEvidenceStorage(IOptions<EvidenceOptions> options, IWebHostEnvironment env, TimeProvider time)
    {
        _time = time;
        var path = options.Value.Path;
        _root = System.IO.Path.GetFullPath(System.IO.Path.IsPathRooted(path) ? path : System.IO.Path.Combine(env.ContentRootPath, path));
        Directory.CreateDirectory(_root);
    }

    public string Root => _root;

    public async Task<string> SaveAsync(Stream content, string extension, int cameraId, CancellationToken ct = default)
    {
        var day = _time.GetUtcNow().UtcDateTime.ToString("yyyyMMdd");
        var file = $"cam{cameraId}-{Guid.NewGuid():N}.{extension}";
        var folder = System.IO.Path.Combine(_root, day);
        Directory.CreateDirectory(folder);

        await using (var target = File.Create(System.IO.Path.Combine(folder, file)))
            await content.CopyToAsync(target, ct);

        return $"{UrlPrefix}{day}/{file}";
    }

    public Stream? OpenRead(string day, string file)
    {
        if (!IsValid(day, file)) return null;
        var full = System.IO.Path.Combine(_root, day, file);
        return File.Exists(full) ? File.OpenRead(full) : null;
    }

    public void Delete(string evidenceUrl)
    {
        if (!evidenceUrl.StartsWith(UrlPrefix, StringComparison.Ordinal)) return;
        var parts = evidenceUrl[UrlPrefix.Length..].Split('/');
        if (parts.Length != 2 || !IsValid(parts[0], parts[1])) return;

        try { File.Delete(System.IO.Path.Combine(_root, parts[0], parts[1])); }
        catch (IOException) { /* best effort */ }
    }

    // Only names this class generates: no "..", no separators, no other extensions.
    public static bool IsValid(string day, string file) => DayPattern().IsMatch(day) && FilePattern().IsMatch(file);

    [GeneratedRegex(@"^\d{8}$")]
    private static partial Regex DayPattern();

    [GeneratedRegex(@"^cam\d+-[0-9a-f]{32}\.(jpg|png)$")]
    private static partial Regex FilePattern();
}
