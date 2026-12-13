using System.Text.Json;
using Dloizides.Realtime.AspNetCore.Tests.Support;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.SignalR.Client;
using Shouldly;

namespace Dloizides.Realtime.AspNetCore.Tests;

public sealed class LiveHubTests
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(500);

    [Fact]
    public async Task Publish_WithMemberOfAudience_DeliversTopicAndPayload()
    {
        await using var host = await LiveTestHost.StartAsync();
        await using var tenantA = await host.ConnectAsync("tenant:A");
        var received = Receive(tenantA);
        await host.WaitForMemberAsync("tenant:A");

        await host.Publisher.PublishAsync("tenant:A", "dashboard.stats", new { total = 7 }, CancellationToken.None);

        var message = await received.WaitAsync(Wait);
        message.GetProperty("topic").GetString().ShouldBe("dashboard.stats");
        message.GetProperty("payload").GetProperty("total").GetInt32().ShouldBe(7);
    }

    [Fact]
    public async Task Publish_WithOtherTenantConnected_NeverReachesTheOtherTenant()
    {
        await using var host = await LiveTestHost.StartAsync();
        await using var tenantA = await host.ConnectAsync("tenant:A");
        await using var tenantB = await host.ConnectAsync("tenant:B");
        var toA = Receive(tenantA);
        var toB = Receive(tenantB);
        await host.WaitForMemberAsync("tenant:A");
        await host.WaitForMemberAsync("tenant:B");

        await host.Publisher.PublishAsync("tenant:A", "dashboard.stats", new { total = 7 }, CancellationToken.None);

        (await toA.WaitAsync(Wait)).GetProperty("payload").GetProperty("total").GetInt32().ShouldBe(7);
        (await Task.WhenAny(toB, Task.Delay(Quiet))).ShouldNotBe(toB);
    }

    [Fact]
    public async Task Connect_WithoutAudience_IsRefusedBeforeTheUpgrade()
    {
        await using var host = await LiveTestHost.StartAsync();

        var refused = await Should.ThrowAsync<InvalidOperationException>(() => host.ConnectAsync(audience: null));

        refused.Message.ShouldContain("401");
    }

    [Fact]
    public async Task Connect_WithForeignOrigin_IsRefusedBeforeTheUpgrade()
    {
        await using var host = await LiveTestHost.StartAsync();

        var refused = await Should.ThrowAsync<InvalidOperationException>(() => host.ConnectAsync("tenant:A", origin: "https://evil.example"));

        refused.Message.ShouldContain("403");
    }

    [Fact]
    public async Task Recheck_WhenTheSessionEnded_ClosesTheSocketAndStopsFrames()
    {
        await using var host = await LiveTestHost.StartAsync();
        await using var tenantA = await host.ConnectAsync("tenant:A");
        var closed = Closed(tenantA);
        await host.WaitForMemberAsync("tenant:A");
        host.Revoked.Revoke("tenant:A");

        await host.Membership.RecheckAsync(CancellationToken.None);

        await closed.WaitAsync(Wait);
        tenantA.State.ShouldBe(HubConnectionState.Disconnected);
    }

    [Fact]
    public async Task Recheck_WhenTheConnectingRequestIsDisposed_ReadsTheCapturedRequest()
    {
        await using var host = await LiveTestHost.StartAsync();
        await using var tenantA = await host.ConnectAsync("tenant:A");
        await host.WaitForMemberAsync("tenant:A");
        foreach (var connecting in host.Revoked.SeenContexts.OfType<DefaultHttpContext>())
            connecting.Uninitialize();

        await host.Membership.RecheckAsync(CancellationToken.None);

        host.IsMember("tenant:A").ShouldBeTrue();
    }

    private static Task<JsonElement> Receive(HubConnection connection)
    {
        var received = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.On<JsonElement>(LiveProtocol.MethodName, message => received.TrySetResult(message));
        return received.Task;
    }

    private static Task Closed(HubConnection connection)
    {
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        if (connection.State == HubConnectionState.Disconnected)
            closed.TrySetResult();
        connection.Closed += _ =>
        {
            closed.TrySetResult();
            return Task.CompletedTask;
        };
        return closed.Task;
    }
}
