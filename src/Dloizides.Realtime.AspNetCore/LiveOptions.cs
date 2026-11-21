namespace Dloizides.Realtime.AspNetCore;

/// <summary>Settings for the live hub and its server-side polling publisher.</summary>
public sealed class LiveOptions
{
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(15);

    public IList<string> AllowedOrigins { get; } = new List<string>();
}
