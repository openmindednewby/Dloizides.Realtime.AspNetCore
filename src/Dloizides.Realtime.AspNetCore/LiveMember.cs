using Microsoft.AspNetCore.Http;

namespace Dloizides.Realtime.AspNetCore;

internal sealed record LiveMember(IReadOnlyCollection<string> Audiences, HttpContext Context, Action Abort);
