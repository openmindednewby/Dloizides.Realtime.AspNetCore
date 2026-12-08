using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Dloizides.Realtime.AspNetCore;

internal static class LiveGate
{
    private const string AudiencesKey = "Dloizides.Realtime.Audiences";
    private const string NegotiateSuffix = "/negotiate";

    public static RequestDelegate Wrap(RequestDelegate next) => async context =>
    {
        if (await AdmitAsync(context))
            await next(context);
    };

    public static IReadOnlyCollection<string>? AudiencesOf(HttpContext context) =>
        context.Items.TryGetValue(AudiencesKey, out var audiences) ? audiences as IReadOnlyCollection<string> : null;

    private static async Task<bool> AdmitAsync(HttpContext context)
    {
        var services = context.RequestServices;
        var metrics = services.GetRequiredService<LiveMetrics>();
        if (!LiveOrigin.IsAllowed(context.Request, services.GetRequiredService<IOptions<LiveOptions>>().Value.AllowedOrigins))
            return Refuse(context, metrics, LiveRejectReasons.Origin, StatusCodes.Status403Forbidden);
        if (context.Request.Path.Value?.EndsWith(NegotiateSuffix, StringComparison.Ordinal) == true)
            return true;
        var audiences = await services.GetRequiredService<ILiveAudienceResolver>().ResolveAsync(context, context.RequestAborted);
        if (audiences.Count == 0)
            return Refuse(context, metrics, LiveRejectReasons.NoAudience, StatusCodes.Status401Unauthorized);
        context.Items[AudiencesKey] = audiences;
        return true;
    }

    private static bool Refuse(HttpContext context, LiveMetrics metrics, string reason, int status)
    {
        metrics.Rejected(reason);
        context.Response.StatusCode = status;
        return false;
    }
}
