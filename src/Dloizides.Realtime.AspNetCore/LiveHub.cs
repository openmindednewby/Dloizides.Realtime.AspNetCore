using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;

namespace Dloizides.Realtime.AspNetCore;

internal sealed class LiveHub : Hub
{
    private readonly ILiveAudienceResolver _resolver;
    private readonly LiveAudienceRegistry _registry;
    private readonly LiveOptions _options;

    public LiveHub(ILiveAudienceResolver resolver, LiveAudienceRegistry registry, IOptions<LiveOptions> options)
    {
        _resolver = resolver;
        _registry = registry;
        _options = options.Value;
    }

    public override async Task OnConnectedAsync()
    {
        var http = Context.GetHttpContext();
        if (http is null || !LiveOrigin.IsAllowed(http.Request, _options.AllowedOrigins))
        {
            Context.Abort();
            return;
        }
        var audiences = await _resolver.ResolveAsync(http, Context.ConnectionAborted);
        if (audiences.Count == 0)
        {
            Context.Abort();
            return;
        }
        foreach (var audience in audiences)
            await Groups.AddToGroupAsync(Context.ConnectionId, audience, Context.ConnectionAborted);
        _registry.Join(Context.ConnectionId, new LiveMember(audiences, http));
        await base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        _registry.Leave(Context.ConnectionId);
        return base.OnDisconnectedAsync(exception);
    }
}
