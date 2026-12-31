using Yarp.ReverseProxy.Configuration;

namespace D9bolic.PlanningPoker.UI.Blazor.Server.Proxy;

/// <summary>
/// Same-origin reverse proxy for the backend APIs called by the WebAssembly client.
/// The browser only talks to this UI origin (<c>/proxy/{api}/...</c>); this host forwards the
/// request, including the <c>Authorization</c> header and WebSocket upgrades (SignalR), to the
/// absolute URL configured under <c>API:URL:{api}</c>. This keeps the browser away from the
/// API ports, whose self-signed certificate it would otherwise have to trust per port.
/// </summary>
public static class ApiReverseProxyExtensions
{
    /// <summary>Path prefix under which every proxied API is exposed on the UI origin.</summary>
    public const string ProxyPathPrefix = "/proxy";

    /// <summary>
    /// Registers one YARP route and cluster per absolute URL in the <c>API:URL</c> section:
    /// <c>/proxy/{lower-case key}/{**rest}</c> is forwarded to <c>{API:URL:key}/{rest}</c>.
    /// Entries that are empty or relative are skipped. The proxy accepts the backends'
    /// self-signed certificate; the routes are anonymous at the proxy because the APIs
    /// authorize the forwarded bearer token themselves.
    /// </summary>
    public static IServiceCollection AddD9bolicApiReverseProxy(this IServiceCollection services, IConfiguration configuration)
    {
        List<RouteConfig> proxyRoutes = new();
        List<ClusterConfig> proxyClusters = new();

        foreach (IConfigurationSection apiUrlSection in configuration.GetSection("API:URL").GetChildren())
        {
            if (!Uri.TryCreate(apiUrlSection.Value, UriKind.Absolute, out Uri? destinationUri))
            {
                continue;
            }

            string apiName = apiUrlSection.Key.ToLowerInvariant();
            string clusterId = $"{apiName}-api";
            string routePathPrefix = $"{ProxyPathPrefix}/{apiName}";

            proxyRoutes.Add(new RouteConfig
            {
                RouteId = $"{clusterId}-route",
                ClusterId = clusterId,
                AuthorizationPolicy = "anonymous",
                Match = new RouteMatch { Path = $"{routePathPrefix}/{{**remainder}}" },
                Transforms = [new Dictionary<string, string> { ["PathRemovePrefix"] = routePathPrefix }],
            });

            proxyClusters.Add(new ClusterConfig
            {
                ClusterId = clusterId,
                Destinations = new Dictionary<string, DestinationConfig>
                {
                    ["primary"] = new() { Address = destinationUri.ToString() },
                },
            });
        }

        services.AddReverseProxy()
            .LoadFromMemory(proxyRoutes, proxyClusters)
            .ConfigureHttpClient((_, handler) =>
                handler.SslOptions.RemoteCertificateValidationCallback = (_, _, _, _) => true);

        return services;
    }
}
