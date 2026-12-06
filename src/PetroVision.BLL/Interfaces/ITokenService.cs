using PetroVision.DAL.Entities;

namespace PetroVision.BLL.Interfaces;

public interface ITokenService
{
    (string Token, DateTime ExpiresAt) CreateToken(User user);

    /// <summary>
    /// A short-lived token for &lt;img src&gt; / video URLs (scope "media"): same user and rights, but it only
    /// opens pictures and video, so a URL that ends up in a log or the browser history is worth little.
    /// </summary>
    (string Token, DateTime ExpiresAt) CreateMediaToken(System.Security.Claims.ClaimsPrincipal user);
}
