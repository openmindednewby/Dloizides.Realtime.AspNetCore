using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Routing;

namespace Dloizides.Realtime.AspNetCore;

/// <summary>Maps the live hub on WebSockets only; a foreign origin or no audience is refused before the upgrade.</summary>
public static class LiveEndpointRouteBuilderExtensions
{
    public static HubEndpointConventionBuilder MapLiveHub(this IEndpointRouteBuilder endpoints, string pattern)
    {
        var hub = endpoints.MapHub<LiveHub>(pattern, options => options.Transports = HttpTransportType.WebSockets);
        hub.Add(endpoint =>
        {
            if (endpoint.RequestDelegate is { } next)
                endpoint.RequestDelegate = LiveGate.Wrap(next);
        });
        return hub;
    }
}
