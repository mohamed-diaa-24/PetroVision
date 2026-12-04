using Microsoft.AspNetCore.HttpOverrides;

namespace PetroVision.API.Extensions;

public static class ForwardedHeadersExtensions
{
    // Behind a reverse proxy (the frontend's nginx container) every request comes from the proxy's IP,
    // so the per-IP "auth" rate limit would be shared by all users. Reading X-Forwarded-For fixes that.
    //
    // Only proxies listed in ReverseProxy:TrustedNetworks are believed (CIDR, e.g. "172.16.0.0/12").
    // Empty (the default) = the headers are ignored and the API behaves exactly as before.
    // Careful: ASP.NET trusts EVERY proxy when both trust lists are empty, so "no networks" must mean "off".
    public static IServiceCollection AddReverseProxySupport(this IServiceCollection services, IConfiguration configuration)
    {
        var networks = configuration.GetSection("ReverseProxy:TrustedNetworks").Get<string[]>() ?? [];

        return services.Configure<ForwardedHeadersOptions>(o =>
        {
            o.ForwardedHeaders = networks.Length == 0
                ? ForwardedHeaders.None
                : ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            o.ForwardLimit = 1;   // only the address the trusted proxy itself saw (the last hop)
            o.KnownIPNetworks.Clear();
            o.KnownProxies.Clear();
            foreach (var network in networks)
                o.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
        });
    }
}
