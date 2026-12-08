namespace Dloizides.Realtime.AspNetCore;

/// <summary>The meter and instrument names the live hub reports, for the app's metrics exporter.</summary>
public static class LiveMeter
{
    public const string Name = "Dloizides.Realtime";
    public const string Connections = "live_connections";
    public const string ConnectRejected = "live_connect_rejected_total";
    public const string Pushes = "live_push_total";
    public const string SourceReadSeconds = "live_source_read_seconds";
    public const string SourceErrors = "live_source_errors_total";
}
