using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Dloizides.Realtime.AspNetCore;

internal sealed partial class LivePollingPublisher : BackgroundService
{
    private const char KeySeparator = '|';

    private readonly IServiceScopeFactory _scopes;
    private readonly LiveAudienceRegistry _registry;
    private readonly ILivePublisher _publisher;
    private readonly LiveMetrics _metrics;
    private readonly LiveOptions _options;
    private readonly TimeProvider _clock;
    private readonly ILogger<LivePollingPublisher> _logger;
    private readonly ConcurrentDictionary<string, string> _lastSent = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, DateTimeOffset> _lastRead = new(StringComparer.Ordinal);

    public LivePollingPublisher(
        IServiceScopeFactory scopes,
        LiveAudienceRegistry registry,
        ILivePublisher publisher,
        LiveMetrics metrics,
        IOptions<LiveOptions> options,
        TimeProvider clock,
        ILogger<LivePollingPublisher> logger)
    {
        _scopes = scopes;
        _registry = registry;
        _publisher = publisher;
        _metrics = metrics;
        _options = options.Value;
        _clock = clock;
        _logger = logger;
    }

    public async Task PublishChangesAsync(CancellationToken cancellationToken)
    {
        var active = _registry.Active();
        ForgetInactive(_lastSent, active);
        ForgetInactive(_lastRead, active);
        using var scope = _scopes.CreateScope();
        var sources = scope.ServiceProvider.GetServices<ILiveSource>().ToList();
        var now = _clock.GetUtcNow();
        foreach (var audience in active)
        {
            var member = _registry.MemberOf(audience);
            if (member is null)
                continue;
            foreach (var source in sources.Where(source => IsDue(KeyOf(audience, source), source, now)))
                await PublishIfChangedAsync(source, audience, member, cancellationToken);
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(_options.TickInterval, _clock);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await PublishChangesAsync(stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                LogRoundFailed(_logger, exception);
            }
        }
    }

    private static string KeyOf(string audience, ILiveSource source) => audience + KeySeparator + source.Topic;

    private static void ForgetInactive<TValue>(ConcurrentDictionary<string, TValue> byKey, IReadOnlyCollection<string> active)
    {
        foreach (var key in byKey.Keys.Where(key => !active.Contains(key.Split(KeySeparator)[0], StringComparer.Ordinal)))
            byKey.TryRemove(key, out _);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Live publish round failed")]
    private static partial void LogRoundFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Live source {Topic} read failed; the last snapshot stays")]
    private static partial void LogSourceFailed(ILogger logger, string topic, Exception exception);

    private bool IsDue(string key, ILiveSource source, DateTimeOffset now)
    {
        if (_lastRead.TryGetValue(key, out var last) && now - last < (source.Interval ?? _options.PollInterval))
            return false;
        _lastRead[key] = now;
        return true;
    }

    private async Task PublishIfChangedAsync(ILiveSource source, string audience, HttpContext member, CancellationToken cancellationToken)
    {
        var payload = await ReadAsync(source, audience, member, cancellationToken);
        if (payload is null)
            return;
        var key = KeyOf(audience, source);
        var json = JsonSerializer.Serialize(payload);
        if (_lastSent.TryGetValue(key, out var previous) && string.Equals(previous, json, StringComparison.Ordinal))
            return;
        await _publisher.PublishAsync(audience, source.Topic, payload, cancellationToken);
        _metrics.Pushed(source.Topic);
        _lastSent[key] = json;
    }

    private async Task<object?> ReadAsync(ILiveSource source, string audience, HttpContext member, CancellationToken cancellationToken)
    {
        var started = _clock.GetTimestamp();
        try
        {
            return await source.ReadAsync(audience, member, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _metrics.SourceFailed(source.Topic);
            LogSourceFailed(_logger, source.Topic, exception);
            return null;
        }
        finally
        {
            _metrics.SourceRead(source.Topic, _clock.GetElapsedTime(started).TotalSeconds);
        }
    }
}
