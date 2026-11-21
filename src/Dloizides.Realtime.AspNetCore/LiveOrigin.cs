using Microsoft.AspNetCore.Http;

namespace Dloizides.Realtime.AspNetCore;

internal static class LiveOrigin
{
    public static bool IsAllowed(HttpRequest request, IEnumerable<string> allowedOrigins)
    {
        var origin = request.Headers.Origin.ToString();
        if (!Uri.TryCreate(origin, UriKind.Absolute, out var parsed))
            return false;
        return string.Equals(parsed.Authority, request.Host.Value, StringComparison.OrdinalIgnoreCase)
            || allowedOrigins.Any(allowed => string.Equals(allowed.TrimEnd('/'), origin.TrimEnd('/'), StringComparison.OrdinalIgnoreCase));
    }
}
