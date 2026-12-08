using System.Diagnostics.Metrics;

namespace Dloizides.Realtime.AspNetCore;

internal sealed class LiveMetrics
{
    private const string TopicTag = "topic";
    private const string ReasonTag = "reason";

    private readonly UpDownCounter<long> _connections;
    private readonly Counter<long> _rejected;
    private readonly Counter<long> _pushes;
    private readonly Histogram<double> _reads;
    private readonly Counter<long> _errors;

    public LiveMetrics(IMeterFactory meters)
    {
        var meter = meters.Create(LiveMeter.Name);
        _connections = meter.CreateUpDownCounter<long>(LiveMeter.Connections);
        _rejected = meter.CreateCounter<long>(LiveMeter.ConnectRejected);
        _pushes = meter.CreateCounter<long>(LiveMeter.Pushes);
        _reads = meter.CreateHistogram<double>(LiveMeter.SourceReadSeconds);
        _errors = meter.CreateCounter<long>(LiveMeter.SourceErrors);
    }

    public void Connected() => _connections.Add(1);

    public void Disconnected() => _connections.Add(-1);

    public void Rejected(string reason) => _rejected.Add(1, new KeyValuePair<string, object?>(ReasonTag, reason));

    public void Pushed(string topic) => _pushes.Add(1, new KeyValuePair<string, object?>(TopicTag, topic));

    public void SourceRead(string topic, double seconds) => _reads.Record(seconds, new KeyValuePair<string, object?>(TopicTag, topic));

    public void SourceFailed(string topic) => _errors.Add(1, new KeyValuePair<string, object?>(TopicTag, topic));
}
