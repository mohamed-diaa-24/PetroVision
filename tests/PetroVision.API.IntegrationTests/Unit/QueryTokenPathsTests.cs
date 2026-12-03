using Microsoft.AspNetCore.Http;
using PetroVision.API.Extensions;

namespace PetroVision.API.IntegrationTests.Unit;

// Which requests may carry the JWT as ?access_token= (clients that cannot set headers).
public sealed class QueryTokenPathsTests
{
    [Theory]
    [InlineData("/hubs/events")]
    [InlineData("/api/Evidence/20261201/cam1-0123456789abcdef0123456789abcdef.png")]
    [InlineData("/api/evidence/20261201/cam1-0123456789abcdef0123456789abcdef.jpg")]
    [InlineData("/api/Cameras/2/live")]
    [InlineData("/api/cameras/15/live/")]
    public void Allowed(string path) => Assert.True(QueryTokenPaths.Allows(new PathString(path)));

    [Theory]
    [InlineData("/api/Cameras")]
    [InlineData("/api/Cameras/2")]
    [InlineData("/api/Cameras/abc/live")]
    [InlineData("/api/Cameras/2/live/extra")]
    [InlineData("/api/Alerts")]
    [InlineData("/api/Auth/me")]
    [InlineData("/hubsX")]
    public void Not_allowed(string path) => Assert.False(QueryTokenPaths.Allows(new PathString(path)));
}
