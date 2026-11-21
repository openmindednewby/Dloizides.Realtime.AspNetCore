using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Routing;

namespace Dloizides.Realtime.AspNetCore;

/// <summary>Maps the live hub on WebSockets only; a client without a socket falls back to polling.</summary>
public static class LiveEndpointRouteBuilderExtensions
{
    public static HubEndpointConventionBuilder MapLiveHub(this IEndpointRouteBuilder endpoints, string pattern) =>
        endpoints.MapHub<LiveHub>(pattern, options => options.Transports = HttpTransportType.WebSockets);
}
