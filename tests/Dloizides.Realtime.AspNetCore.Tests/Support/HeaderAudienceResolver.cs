using System.Collections.Concurrent;
using Microsoft.AspNetCore.Http;

namespace Dloizides.Realtime.AspNetCore.Tests.Support;

internal sealed class HeaderAudienceResolver : ILiveAudienceResolver
{
    public const string HeaderName = "x-test-audience";

    private readonly RevokedAudiences _revoked;

    public HeaderAudienceResolver(RevokedAudiences revoked)
    {
        _revoked = revoked;
    }

    public Task<IReadOnlyCollection<string>> ResolveAsync(HttpContext context, CancellationToken cancellationToken)
    {
        _revoked.Seen(context);
        var audience = context.Request.Headers[HeaderName].ToString();
        return Task.FromResult<IReadOnlyCollection<string>>(audience.Length == 0 || _revoked.Contains(audience) ? [] : [audience]);
    }
}

internal sealed class RevokedAudiences
{
    private readonly ConcurrentDictionary<string, bool> _revoked = new(StringComparer.Ordinal);
    private readonly ConcurrentQueue<HttpContext> _seen = new();

    public IReadOnlyCollection<HttpContext> SeenContexts => _seen;

    public void Revoke(string audience) => _revoked[audience] = true;

    public bool Contains(string audience) => _revoked.ContainsKey(audience);

    public void Seen(HttpContext context) => _seen.Enqueue(context);
}
