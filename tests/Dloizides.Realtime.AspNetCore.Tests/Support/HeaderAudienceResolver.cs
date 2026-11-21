using Microsoft.AspNetCore.Http;

namespace Dloizides.Realtime.AspNetCore.Tests.Support;

internal sealed class HeaderAudienceResolver : ILiveAudienceResolver
{
    public const string HeaderName = "x-test-audience";

    public Task<IReadOnlyCollection<string>> ResolveAsync(HttpContext context, CancellationToken cancellationToken)
    {
        var audience = context.Request.Headers[HeaderName].ToString();
        IReadOnlyCollection<string> audiences = audience.Length == 0 ? [] : [audience];
        return Task.FromResult(audiences);
    }
}
