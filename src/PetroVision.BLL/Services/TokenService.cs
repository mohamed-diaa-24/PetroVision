using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using PetroVision.BLL.Interfaces;
using PetroVision.BLL.Settings;
using PetroVision.DAL.Entities;

namespace PetroVision.BLL.Services;

public class TokenService : ITokenService
{
    public const string ScopeClaim = "scope";
    public const string MediaScope = "media";
    public static readonly TimeSpan MediaTokenLifetime = TimeSpan.FromMinutes(10);

    // What a media token keeps from the user's token: who, which rights, and the stamp (so it dies with the session).
    private static readonly HashSet<string> MediaClaimTypes = ["sub", "name", "role", "department", "permission", "stamp"];

    private readonly JwtSettings _settings;
    private readonly TimeProvider _time;

    private DateTime UtcNow => _time.GetUtcNow().UtcDateTime;

    public TokenService(IOptions<JwtSettings> settings, TimeProvider time)
    {
        _settings = settings.Value;
        _time = time;
    }

    public (string Token, DateTime ExpiresAt) CreateToken(User user)
    {
        var claims = new List<Claim>
        {
            new("sub", user.Id.ToString()),
            new("name", user.FullName),
            new("email", user.Email),
            new("role", user.Role.ToString()),
            new("stamp", user.SecurityStamp)
        };

        if (user.DepartmentId.HasValue)
            claims.Add(new Claim("department", user.DepartmentId.Value.ToString()));

        claims.AddRange(user.Permissions.Select(p => new Claim("permission", p.Permission.ToString())));

        return Write(claims, UtcNow.AddMinutes(_settings.ExpiryMinutes));
    }

    public (string Token, DateTime ExpiresAt) CreateMediaToken(ClaimsPrincipal user)
    {
        var claims = user.Claims
            .Where(c => MediaClaimTypes.Contains(c.Type))
            .Select(c => new Claim(c.Type, c.Value))
            .Append(new Claim(ScopeClaim, MediaScope))
            .ToList();
        return Write(claims, UtcNow.Add(MediaTokenLifetime));
    }

    private (string Token, DateTime ExpiresAt) Write(List<Claim> claims, DateTime expires)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_settings.Key));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _settings.Issuer,
            audience: _settings.Audience,
            claims: claims,
            expires: expires,
            signingCredentials: credentials);

        return (new JwtSecurityTokenHandler().WriteToken(token), expires);
    }
}
