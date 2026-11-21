using Microsoft.Extensions.DependencyInjection;

namespace Dloizides.Realtime.AspNetCore;

/// <summary>Registers the live hub, its audience resolver, the publisher and the polling round.</summary>
public static class LiveServiceCollectionExtensions
{
    public static IServiceCollection AddLiveUpdates<TResolver>(this IServiceCollection services, Action<LiveOptions>? configure = null)
        where TResolver : class, ILiveAudienceResolver
    {
        services.AddSignalR();
        services.AddOptions<LiveOptions>().Configure(options => configure?.Invoke(options));
        services.AddScoped<ILiveAudienceResolver, TResolver>();
        services.AddSingleton<LiveAudienceRegistry>();
        services.AddSingleton<ILivePublisher, HubLivePublisher>();
        services.AddSingleton<LivePollingPublisher>();
        services.AddHostedService(provider => provider.GetRequiredService<LivePollingPublisher>());
        return services;
    }

    public static IServiceCollection AddLiveSource<TSource>(this IServiceCollection services)
        where TSource : class, ILiveSource
    {
        services.AddScoped<ILiveSource, TSource>();
        return services;
    }
}
