using Mistgate.Config;

namespace Mistgate.Server.Lifecycle;

/// <summary>
/// The graceful stop and the periodic checkpoint (<see cref="RuntimeStateHost"/>). The host's shutdown timeout is
/// raised so the drain's grace period and the final saves fit in it.
/// </summary>
public static class RuntimeStateHostRegistration
{
    private static readonly TimeSpan SaveAllowance = TimeSpan.FromSeconds(60);

    public static IServiceCollection AddRuntimeStateHost(this IServiceCollection services, ServerConfig config)
    {
        var grace = TimeSpan.FromSeconds(Math.Max(0, config.RuntimeState.DrainGraceSeconds));

        services.Configure<HostOptions>(options => options.ShutdownTimeout = grace + SaveAllowance);
        services.AddHostedService<RuntimeStateHost>();

        return services;
    }
}
