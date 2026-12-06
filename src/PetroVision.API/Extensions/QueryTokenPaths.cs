using System.Text.RegularExpressions;

namespace PetroVision.API.Extensions;

// Requests that may carry the JWT in ?access_token= (clients that cannot set headers:
// SignalR WebSockets, <img src> for evidence, the live view and snapshots).
public static partial class QueryTokenPaths
{
    public static bool Allows(PathString path) => path.StartsWithSegments("/hubs") || IsMedia(path);

    // Pictures and video: the only requests a media token (scope "media") is good for.
    public static bool IsMedia(PathString path)
        => path.StartsWithSegments("/api/Evidence", StringComparison.OrdinalIgnoreCase)
           || (path.HasValue && LiveViewPath().IsMatch(path.Value!));

    [GeneratedRegex(@"^/api/Cameras/\d+/(live|snapshot)/?$", RegexOptions.IgnoreCase)]
    private static partial Regex LiveViewPath();
}
