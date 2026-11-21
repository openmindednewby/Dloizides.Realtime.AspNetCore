namespace Dloizides.Realtime.AspNetCore;

/// <summary>Pushes a topic payload to every connection of one audience.</summary>
public interface ILivePublisher
{
    Task PublishAsync(string audience, string topic, object payload, CancellationToken cancellationToken);
}
