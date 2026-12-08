using System.Diagnostics.Metrics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.Metrics.Testing;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Shouldly;

namespace Dloizides.Realtime.AspNetCore.Tests;

public sealed class LivePollingPublisherTests
{
    [Fact]
    public async Task PublishChanges_WithUnchangedSnapshot_PublishesOnce()
    {
        var clock = new FakeTimeProvider();
        var round = Round(new MutableSource { Value = 3 }, out var sent, clock, "tenant:A");
        await round.PublishChangesAsync(CancellationToken.None);
        clock.Advance(TimeSpan.FromSeconds(15));

        await round.PublishChangesAsync(CancellationToken.None);

        sent.ShouldBe(["tenant:A/counts/3"]);
    }

    [Fact]
    public async Task PublishChanges_WithChangedSnapshot_PublishesTheNewValue()
    {
        var source = new MutableSource { Value = 3 };
        var clock = new FakeTimeProvider();
        var round = Round(source, out var sent, clock, "tenant:A");
        await round.PublishChangesAsync(CancellationToken.None);
        source.Value = 4;
        clock.Advance(TimeSpan.FromSeconds(15));

        await round.PublishChangesAsync(CancellationToken.None);

        sent.ShouldBe(["tenant:A/counts/3", "tenant:A/counts/4"]);
    }

    [Fact]
    public async Task PublishChanges_WithTwoAudiences_ReadsEachThroughItsOwnMember()
    {
        var source = new MutableSource { Value = 1 };
        var round = Round(source, out var sent, new FakeTimeProvider(), "tenant:A", "tenant:B");

        await round.PublishChangesAsync(CancellationToken.None);

        source.Reads.ShouldBe(["tenant:A<-tenant:A", "tenant:B<-tenant:B"], ignoreOrder: true);
        sent.ShouldBe(["tenant:A/counts/1", "tenant:B/counts/1"], ignoreOrder: true);
    }

    [Fact]
    public async Task PublishChanges_WithNullSnapshot_PublishesNothing()
    {
        var round = Round(new MutableSource { Value = null }, out var sent, new FakeTimeProvider(), "tenant:A");

        await round.PublishChangesAsync(CancellationToken.None);

        sent.ShouldBeEmpty();
    }

    [Fact]
    public async Task PublishChanges_WhenReadAgainWithinTheInterval_ReadsTheTopicOncePerInterval()
    {
        var clock = new FakeTimeProvider();
        var source = new MutableSource { Value = 1, Every = TimeSpan.FromSeconds(2) };
        var round = Round(source, out _, clock, "tenant:A");
        await round.PublishChangesAsync(CancellationToken.None);
        clock.Advance(TimeSpan.FromSeconds(1));
        await round.PublishChangesAsync(CancellationToken.None);
        clock.Advance(TimeSpan.FromSeconds(1));

        await round.PublishChangesAsync(CancellationToken.None);

        source.Reads.ShouldBe(["tenant:A<-tenant:A", "tenant:A<-tenant:A"]);
    }

    [Fact]
    public async Task PublishChanges_WithAFailingSource_CountsTheErrorAndServesTheOtherAudience()
    {
        var source = new MutableSource { Value = 5, FailFor = "tenant:A" };
        var round = Round(source, out var sent, new FakeTimeProvider(), "tenant:A", "tenant:B");
        using var errors = new MetricCollector<long>(Meters, LiveMeter.Name, LiveMeter.SourceErrors);

        await round.PublishChangesAsync(CancellationToken.None);

        sent.ShouldBe(["tenant:B/counts/5"]);
        errors.GetMeasurementSnapshot().Sum(measurement => measurement.Value).ShouldBe(1);
    }

    [Fact]
    public async Task PublishChanges_WithAChangedSnapshot_CountsOnePushForTheTopic()
    {
        var round = Round(new MutableSource { Value = 9 }, out _, new FakeTimeProvider(), "tenant:A");
        using var pushes = new MetricCollector<long>(Meters, LiveMeter.Name, LiveMeter.Pushes);

        await round.PublishChangesAsync(CancellationToken.None);

        pushes.GetMeasurementSnapshot().ShouldHaveSingleItem().Tags["topic"].ShouldBe("counts");
    }

    private static readonly IMeterFactory Meters = new ServiceCollection().AddMetrics().BuildServiceProvider().GetRequiredService<IMeterFactory>();

    private static LivePollingPublisher Round(MutableSource source, out List<string> sent, TimeProvider clock, params string[] audiences)
    {
        var registry = new LiveAudienceRegistry();
        foreach (var audience in audiences)
        {
            var member = new DefaultHttpContext();
            member.Items["audience"] = audience;
            registry.Join("conn-" + audience, new LiveMember([audience], member, () => { }));
        }
        var publisher = new RecordingPublisher();
        sent = publisher.Sent;
        var services = new ServiceCollection().AddSingleton<ILiveSource>(source).BuildServiceProvider();
        return new LivePollingPublisher(
            services.GetRequiredService<IServiceScopeFactory>(),
            registry,
            publisher,
            new LiveMetrics(Meters),
            Options.Create(new LiveOptions()),
            clock,
            NullLogger<LivePollingPublisher>.Instance);
    }

    private sealed class MutableSource : ILiveSource
    {
        public int? Value { get; set; }

        public TimeSpan? Every { get; init; }

        public string? FailFor { get; init; }

        public List<string> Reads { get; } = [];

        public string Topic => "counts";

        public TimeSpan? Interval => Every;

        public Task<object?> ReadAsync(string audience, HttpContext member, CancellationToken cancellationToken)
        {
            Reads.Add(audience + "<-" + member.Items["audience"]);
            if (string.Equals(audience, FailFor, StringComparison.Ordinal))
                throw new HttpRequestException("upstream down");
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
