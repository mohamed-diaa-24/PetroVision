namespace PetroVision.BLL.Rules;

// The stream sources a camera can have: what the connection test can open and the AI engine can read.
public static class StreamUrlRules
{
    public const string Example = "rtsp://192.168.1.20:554/stream1";

    // Scheme -> port used when the URL has none.
    public static readonly IReadOnlyDictionary<string, int> DefaultPorts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
    {
        ["rtsp"] = 554,
        ["rtsps"] = 322,
        ["rtmp"] = 1935,
        ["http"] = 80,
        ["https"] = 443
    };

    /// <summary>Null when the URL is usable, otherwise what is wrong with it (shown to the user).</summary>
    public static string? Problem(string? url)
    {
        if (!Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri) || string.IsNullOrEmpty(uri.Host))
            return $"Enter a full stream URL, for example {Example}";

        if (!DefaultPorts.ContainsKey(uri.Scheme))
            return $"Unsupported stream type \"{uri.Scheme}\". Use rtsp, rtsps, rtmp, http or https.";

        return null;
    }

    public static int PortOf(Uri uri) => uri.IsDefaultPort || uri.Port <= 0 ? DefaultPorts[uri.Scheme] : uri.Port;
}
