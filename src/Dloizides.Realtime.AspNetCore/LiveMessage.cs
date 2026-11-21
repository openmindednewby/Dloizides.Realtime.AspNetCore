namespace Dloizides.Realtime.AspNetCore;

/// <summary>The wire shape a client receives on <see cref="LiveProtocol.MethodName"/>.</summary>
public sealed record LiveMessage(string Topic, object Payload);
