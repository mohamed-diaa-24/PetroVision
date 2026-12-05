namespace PetroVision.BLL.Security;

// Camera addresses carry the camera's password ("rtsp://admin:secret@10.0.0.5/stream1"). People who
// manage cameras need the full address to edit it; everyone else sees it with the password replaced.
public static class StreamUrlRedactor
{
    public const string Mask = "***";

    private static readonly string[] SecretQueryKeys = ["password", "pass", "pwd", "passwd", "token", "key", "secret"];

    public static string Redact(string? url)
    {
        if (string.IsNullOrEmpty(url)) return string.Empty;

        var schemeEnd = url.IndexOf("://", StringComparison.Ordinal);
        if (schemeEnd < 0) return url;

        var authorityStart = schemeEnd + 3;
        var authorityEnd = url.IndexOfAny(['/', '?', '#'], authorityStart);
        if (authorityEnd < 0) authorityEnd = url.Length;

        // user:password@host - the last "@" ends the user info (a raw "@" in a password comes before it)
        var at = url.LastIndexOf('@', authorityEnd - 1, authorityEnd - authorityStart);
        if (at > authorityStart)
        {
            var colon = url.IndexOf(':', authorityStart, at - authorityStart);
            if (colon >= 0 && colon < at - 1)
            {
                url = string.Concat(url.AsSpan(0, colon + 1), Mask, url.AsSpan(at));
                authorityEnd = url.IndexOfAny(['/', '?', '#'], authorityStart);
                if (authorityEnd < 0) authorityEnd = url.Length;
            }
        }

        // Some cameras take credentials as query parameters (?user=admin&password=secret).
        var query = url.IndexOf('?', authorityEnd);
        if (query < 0) return url;

        var fragment = url.IndexOf('#', query);
        var queryText = fragment < 0 ? url[(query + 1)..] : url[(query + 1)..fragment];
        var parts = queryText.Split('&').Select(part =>
        {
            var eq = part.IndexOf('=');
            if (eq <= 0) return part;
            var key = part[..eq];
            return SecretQueryKeys.Contains(key, StringComparer.OrdinalIgnoreCase) ? $"{key}={Mask}" : part;
        });

        return string.Concat(url.AsSpan(0, query + 1), string.Join('&', parts), fragment < 0 ? "" : url[fragment..]);
    }
}
