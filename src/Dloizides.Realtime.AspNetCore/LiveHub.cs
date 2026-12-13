using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;

namespace Dloizides.Realtime.AspNetCore;

internal sealed class LiveHub : Hub
{
    private readonly ILiveAudienceResolver _resolver;
    private readonly LiveAudienceRegistry _registry;
    private readonly LiveMetrics _metrics;
    private readonly LiveOptions _options;

    public LiveHub(ILiveAudienceResolver resolver, LiveAudienceRegistry registry, LiveMetrics metrics, IOptions<LiveOptions> options)
    {
        _resolver = resolver;
        _registry = registry;
        _metrics = metrics;
        _options = options.Value;
    }

    public override async Task OnConnectedAsync()
    {
        var http = Context.GetHttpContext();
        if (http is null || !LiveOrigin.IsAllowed(http.Request, _options.AllowedOrigins))
        {
            _metrics.Rejected(LiveRejectReasons.Origin);
            Context.Abort();
            return;
        }
        var audiences = LiveGate.AudiencesOf(http) ?? await _resolver.ResolveAsync(http, Context.ConnectionAborted);
        if (audiences.Count == 0)
        {
            _metrics.Rejected(LiveRejectReasons.NoAudience);
            Context.Abort();
            return;
        }
        foreach (var audience in audiences)
            await Groups.AddToGroupAsync(Context.ConnectionId, audience, Context.ConnectionAborted);
        _registry.Join(Context.ConnectionId, new LiveMember(audiences, LiveMemberSnapshot.Of(http), Context.Abort));
        _metrics.Connected();
        await base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        if (_registry.Leave(Context.ConnectionId))
            _metrics.Disconnected();
        return base.OnDisconnectedAsync(exception);
    }
}
