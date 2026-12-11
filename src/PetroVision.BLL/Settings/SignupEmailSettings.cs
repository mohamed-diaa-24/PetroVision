namespace PetroVision.BLL.Settings;

public sealed class SignupEmailSettings
{
    public string? SignInUrl { get; set; }

    public bool HasValidSignInUrl => string.IsNullOrWhiteSpace(SignInUrl) || GetSignInUri() is not null;

    public Uri? GetSignInUri() =>
        Uri.TryCreate(SignInUrl, UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp) &&
        string.IsNullOrEmpty(uri.UserInfo) ? uri : null;
}
