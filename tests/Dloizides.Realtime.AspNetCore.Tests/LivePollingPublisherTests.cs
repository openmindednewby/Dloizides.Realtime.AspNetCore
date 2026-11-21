using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Dloizides.Realtime.AspNetCore.Tests;

public sealed class LivePollingPublisherTests
{
    [Fact]
    public async Task PublishChanges_WithUnchangedSnapshot_PublishesOnce()
    {
        var round = Round(new MutableSource { Value = 3 }, out var sent, "tenant:A");
        await round.PublishChangesAsync(CancellationToken.None);

        await round.PublishChangesAsync(CancellationToken.None);

        sent.ShouldBe(["tenant:A/counts/3"]);
    }

    [Fact]
    public async Task PublishChanges_WithChangedSnapshot_PublishesTheNewValue()
    {
        var source = new MutableSource { Value = 3 };
        var round = Round(source, out var sent, "tenant:A");
        await round.PublishChangesAsync(CancellationToken.None);
        source.Value = 4;

        await round.PublishChangesAsync(CancellationToken.None);

        sent.ShouldBe(["tenant:A/counts/3", "tenant:A/counts/4"]);
    }

    [Fact]
    public async Task PublishChanges_WithTwoAudiences_ReadsEachThroughItsOwnMember()
    {
        var source = new MutableSource { Value = 1 };
        var round = Round(source, out var sent, "tenant:A", "tenant:B");

        await round.PublishChangesAsync(CancellationToken.None);

        source.Reads.ShouldBe(["tenant:A<-tenant:A", "tenant:B<-tenant:B"], ignoreOrder: true);
        sent.ShouldBe(["tenant:A/counts/1", "tenant:B/counts/1"], ignoreOrder: true);
    }

    [Fact]
    public async Task PublishChanges_WithNullSnapshot_PublishesNothing()
    {
        var round = Round(new MutableSource { Value = null }, out var sent, "tenant:A");

        await round.PublishChangesAsync(CancellationToken.None);

        sent.ShouldBeEmpty();
    }

    private static LivePollingPublisher Round(MutableSource source, out List<string> sent, params string[] audiences)
    {
        var registry = new LiveAudienceRegistry();
        foreach (var audience in audiences)
        {
            var member = new DefaultHttpContext();
            member.Items["audience"] = audience;
            registry.Join("conn-" + audience, new LiveMember([audience], member));
        }
        var publisher = new RecordingPublisher();
        sent = publisher.Sent;
        var services = new ServiceCollection().AddSingleton<ILiveSource>(source).BuildServiceProvider();
        return new LivePollingPublisher(
            services.GetRequiredService<IServiceScopeFactory>(),
            registry,
            publisher,
            Options.Create(new LiveOptions()),
            NullLogger<LivePollingPublisher>.Instance);
    }

    private sealed class MutableSource : ILiveSource
    {
        public int? Value { get; set; }

        public List<string> Reads { get; } = [];

        public string Topic => "counts";

        public Task<object?> ReadAsync(string audience, HttpContext member, CancellationToken cancellationToken)
        {
            Reads.Add(audience + "<-" + member.Items["audience"]);
            return Task.FromResult<object?>(Value);
        }
    }

    private sealed class RecordingPublisher : ILivePublisher
    {
        public List<string> Sent { get; } = [];

        public Task PublishAsync(string audience, string topic, object payload, CancellationToken cancellationToken)
        {
            Sent.Add(audience + "/" + topic + "/" + payload);
            return Task.CompletedTask;
        }
    }
}
