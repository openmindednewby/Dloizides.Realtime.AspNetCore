using Microsoft.AspNetCore.Http;

namespace Dloizides.Realtime.AspNetCore;

internal static class LiveMemberSnapshot
{
    public static HttpContext Of(HttpContext live)
    {
        var copy = new DefaultHttpContext { User = live.User, TraceIdentifier = live.TraceIdentifier };
        copy.Request.Method = live.Request.Method;
        copy.Request.Scheme = live.Request.Scheme;
        copy.Request.Host = live.Request.Host;
        copy.Request.PathBase = live.Request.PathBase;
        copy.Request.Path = live.Request.Path;
        copy.Request.QueryString = live.Request.QueryString;
        foreach (var header in live.Request.Headers)
            copy.Request.Headers[header.Key] = header.Value;
        foreach (var item in live.Items)
            copy.Items[item.Key] = item.Value;
        copy.Connection.RemoteIpAddress = live.Connection.RemoteIpAddress;
        return copy;
    }
}
