using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Dloizides.Realtime.AspNetCore;

internal sealed partial class LiveMembershipCheck : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly LiveAudienceRegistry _registry;
    private readonly LiveMetrics _metrics;
    private readonly LiveOptions _options;
    private readonly TimeProvider _clock;
    private readonly ILogger<LiveMembershipCheck> _logger;

    public LiveMembershipCheck(
        IServiceScopeFactory scopes,
        LiveAudienceRegistry registry,
        LiveMetrics metrics,
        IOptions<LiveOptions> options,
        TimeProvider clock,
        ILogger<LiveMembershipCheck> logger)
    {
        _scopes = scopes;
        _registry = registry;
        _metrics = metrics;
        _options = options.Value;
        _clock = clock;
        _logger = logger;
    }

    public async Task RecheckAsync(CancellationToken cancellationToken)
    {
        foreach (var (connectionId, member) in _registry.Members())
        {
            using var scope = _scopes.CreateScope();
            var audiences = await scope.ServiceProvider.GetRequiredService<ILiveAudienceResolver>().ResolveAsync(member.Context, cancellationToken);
            if (audiences.Count > 0)
                continue;
            _metrics.Rejected(LiveRejectReasons.SessionEnded);
            member.Abort();
            if (_registry.Leave(connectionId))
                _metrics.Disconnected();
            LogSessionEnded(_logger);
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(_options.ResolveInterval, _clock);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await RecheckAsync(stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                LogRecheckFailed(_logger, exception);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Live connection closed: session ended")]
    private static partial void LogSessionEnded(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Live membership recheck failed")]
    private static partial void LogRecheckFailed(ILogger logger, Exception exception);
}
