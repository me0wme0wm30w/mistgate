using Microsoft.Extensions.DependencyInjection;

namespace Mistgate.Admin.Components.Hosting;

/// <summary>
/// Runs a piece of panel work with admin services of a scope of its own. A panel connection lives for minutes or hours,
/// so each action and each refresh gets fresh services (and a fresh database context) instead of sharing one for the
/// whole connection.
/// </summary>
public sealed class AdminScopeRunner(IServiceScopeFactory scopes)
{
    public async Task<TResult> RunAsync<TService, TResult>(Func<TService, Task<TResult>> work)
        where TService : notnull
    {
        await using var scope = scopes.CreateAsyncScope();

        return await work(scope.ServiceProvider.GetRequiredService<TService>());
    }

    /// <summary>A read that needs no waiting (lists and states kept in memory).</summary>
    public async Task<TResult> GetAsync<TService, TResult>(Func<TService, TResult> work)
        where TService : notnull
    {
        await using var scope = scopes.CreateAsyncScope();

        return work(scope.ServiceProvider.GetRequiredService<TService>());
    }
}
