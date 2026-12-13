using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Dloizides.Realtime.AspNetCore.Tests.Support;

internal sealed class LiveTestHost : IAsyncDisposable
{
    public const string SameOrigin = "http://localhost";

    private readonly WebApplication _app;

    private LiveTestHost(WebApplication app)
    {
        _app = app;
    }

    public ILivePublisher Publisher => _app.Services.GetRequiredService<ILivePublisher>();

    public RevokedAudiences Revoked => _app.Services.GetRequiredService<RevokedAudiences>();

    public LiveMembershipCheck Membership => _app.Services.GetRequiredService<LiveMembershipCheck>();

    public static async Task<LiveTestHost> StartAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton<RevokedAudiences>();
        builder.Services.AddLiveUpdates<HeaderAudienceResolver>(options =>
        {
            options.PollInterval = TimeSpan.FromHours(1);
            options.TickInterval = TimeSpan.FromHours(1);
            options.ResolveInterval = TimeSpan.FromHours(1);
        });
        var app = builder.Build();
        app.MapLiveHub("/live");
        await app.StartAsync();
        return new LiveTestHost(app);
    }

    public async Task<HubConnection> ConnectAsync(string? audience, string origin = SameOrigin)
    {
        var server = _app.GetTestServer();
        var connection = new HubConnectionBuilder()
            .WithUrl("ws://localhost/live", options =>
            {
                options.Transports = HttpTransportType.WebSockets;
                options.SkipNegotiation = true;
                options.WebSocketFactory = async (context, cancellationToken) =>
                {
                    var client = server.CreateWebSocketClient();
                    client.ConfigureRequest = request =>
                    {
                        request.Headers.Origin = origin;
                        if (audience is not null)
                            request.Headers[HeaderAudienceResolver.HeaderName] = audience;
                    };
                    return await client.ConnectAsync(context.Uri, cancellationToken);
                };
            })
            .Build();
        await connection.StartAsync();
        return connection;
    }

    public async Task WaitForMemberAsync(string audience)
    {
        var registry = _app.Services.GetRequiredService<LiveAudienceRegistry>();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (registry.MemberOf(audience) is null)
            await Task.Delay(20, timeout.Token);
    }

    public bool IsMember(string audience) => _app.Services.GetRequiredService<LiveAudienceRegistry>().MemberOf(audience) is not null;

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
    }
}
