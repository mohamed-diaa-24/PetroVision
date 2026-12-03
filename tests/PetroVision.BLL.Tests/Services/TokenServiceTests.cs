using System.IdentityModel.Tokens.Jwt;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using PetroVision.BLL.Services;
using PetroVision.BLL.Settings;
using PetroVision.BLL.Tests.Infrastructure;
using PetroVision.DAL.Entities;
using PetroVision.DAL.Enums;

namespace PetroVision.BLL.Tests.Services;

public sealed class TokenServiceTests
{
    private readonly FakeTimeProvider _time = TestClock.Create();

    private TokenService CreateService(int expiryMinutes = 480)
        => new(Options.Create(new JwtSettings
        {
            Key = new string('k', 48), Issuer = "PetroVision", Audience = "PetroVision.Clients", ExpiryMinutes = expiryMinutes
        }), _time);

    private static User Agent() => new()
    {
        Id = 42, FullName = "Ahmed S.", Email = "ahmed@petrovision.test", Role = UserRole.Agent,
        DepartmentId = 3, SecurityStamp = "stamp-1"
    };

    [Fact]
    public void Token_carries_the_claims_the_api_reads()
    {
        var (token, _) = CreateService().CreateToken(Agent());

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);
        Assert.Equal("42", jwt.Claims.Single(c => c.Type == "sub").Value);
        Assert.Equal("Agent", jwt.Claims.Single(c => c.Type == "role").Value);
        Assert.Equal("3", jwt.Claims.Single(c => c.Type == "department").Value);
        Assert.Equal("stamp-1", jwt.Claims.Single(c => c.Type == "stamp").Value);
        Assert.Equal("PetroVision", jwt.Issuer);
    }

    [Fact]
    public void Expiry_is_counted_from_the_injected_clock()
    {
        var (_, expiresAt) = CreateService(expiryMinutes: 60).CreateToken(Agent());

        Assert.Equal(_time.UtcNow().AddMinutes(60), expiresAt);
    }

    [Fact]
    public void Owner_token_has_no_department_claim()
    {
        var owner = Agent();
        owner.Role = UserRole.Owner;
        owner.DepartmentId = null;

        var (token, _) = CreateService().CreateToken(owner);

        Assert.DoesNotContain(new JwtSecurityTokenHandler().ReadJwtToken(token).Claims, c => c.Type == "department");
    }
}
