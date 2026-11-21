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
    private readonly LiveOptions _options;
    private readonly ILogger<LivePollingPublisher> _logger;
    private readonly ConcurrentDictionary<string, string> _lastSent = new(StringComparer.Ordinal);

    public LivePollingPublisher(
        IServiceScopeFactory scopes,
        LiveAudienceRegistry registry,
        ILivePublisher publisher,
        IOptions<LiveOptions> options,
        ILogger<LivePollingPublisher> logger)
    {
        _scopes = scopes;
        _registry = registry;
        _publisher = publisher;
        _options = options.Value;
        _logger = logger;
    }

    public async Task PublishChangesAsync(CancellationToken cancellationToken)
    {
        var active = _registry.Active();
        foreach (var key in _lastSent.Keys.Where(key => !active.Contains(key.Split(KeySeparator)[0], StringComparer.Ordinal)))
            _lastSent.TryRemove(key, out _);
        using var scope = _scopes.CreateScope();
        var sources = scope.ServiceProvider.GetServices<ILiveSource>().ToList();
        foreach (var audience in active)
        {
            var member = _registry.MemberOf(audience);
            if (member is null)
                continue;
            foreach (var source in sources)
                await PublishIfChangedAsync(source, audience, member, cancellationToken);
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(_options.PollInterval);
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

    [LoggerMessage(Level = LogLevel.Warning, Message = "Live publish round failed")]
    private static partial void LogRoundFailed(ILogger logger, Exception exception);

    private async Task PublishIfChangedAsync(ILiveSource source, string audience, HttpContext member, CancellationToken cancellationToken)
    {
        var payload = await source.ReadAsync(audience, member, cancellationToken);
        if (payload is null)
            return;
        var key = audience + KeySeparator + source.Topic;
        var json = JsonSerializer.Serialize(payload);
        if (_lastSent.TryGetValue(key, out var previous) && string.Equals(previous, json, StringComparison.Ordinal))
            return;
        await _publisher.PublishAsync(audience, source.Topic, payload, cancellationToken);
        _lastSent[key] = json;
    }
}
