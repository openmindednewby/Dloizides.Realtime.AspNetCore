using Microsoft.AspNetCore.Http;

namespace Dloizides.Realtime.AspNetCore;

/// <summary>Reads the current snapshot of one topic for an audience through one member request; null skips the round.</summary>
public interface ILiveSource
{
    string Topic { get; }

    /// <summary>How often this topic is read per audience; null uses <see cref="LiveOptions.PollInterval"/>.</summary>
    TimeSpan? Interval => null;

    Task<object?> ReadAsync(string audience, HttpContext member, CancellationToken cancellationToken);
}
