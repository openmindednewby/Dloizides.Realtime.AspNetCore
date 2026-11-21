using Microsoft.AspNetCore.SignalR;

namespace Dloizides.Realtime.AspNetCore;

internal sealed class HubLivePublisher : ILivePublisher
{
    private readonly IHubContext<LiveHub> _hub;

    public HubLivePublisher(IHubContext<LiveHub> hub)
    {
        _hub = hub;
    }

    public Task PublishAsync(string audience, string topic, object payload, CancellationToken cancellationToken) =>
        _hub.Clients.Group(audience).SendAsync(LiveProtocol.MethodName, new LiveMessage(topic, payload), cancellationToken);
}
