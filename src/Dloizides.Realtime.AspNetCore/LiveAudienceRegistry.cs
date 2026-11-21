using System.Collections.Concurrent;
using Microsoft.AspNetCore.Http;

namespace Dloizides.Realtime.AspNetCore;

internal sealed class LiveAudienceRegistry
{
    private readonly ConcurrentDictionary<string, LiveMember> _members = new(StringComparer.Ordinal);

    public IReadOnlyCollection<string> Active() =>
        _members.Values.SelectMany(member => member.Audiences).Distinct(StringComparer.Ordinal).ToList();

    public HttpContext? MemberOf(string audience) =>
        _members.Values.FirstOrDefault(member => member.Audiences.Contains(audience, StringComparer.Ordinal))?.Context;

    public void Join(string connectionId, LiveMember member) => _members[connectionId] = member;

    public void Leave(string connectionId) => _members.TryRemove(connectionId, out _);
}
