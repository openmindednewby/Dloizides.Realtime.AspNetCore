using Microsoft.AspNetCore.Http;

namespace Dloizides.Realtime.AspNetCore;

/// <summary>Decides server-side which audiences a connecting user may join; none closes the connection.</summary>
public interface ILiveAudienceResolver
{
    Task<IReadOnlyCollection<string>> ResolveAsync(HttpContext context, CancellationToken cancellationToken);
}
