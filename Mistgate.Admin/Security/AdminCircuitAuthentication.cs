using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Mistgate.Persistence;

namespace Mistgate.Admin.Security;

/// <summary>
/// The signed-in admin of a live panel connection, checked again every half minute: once the account is disabled, its
/// role changes or its password changes, the open panel signs out (the page sends the browser to the sign-in page).
/// </summary>
public sealed class AdminCircuitAuthentication(ILoggerFactory loggers, IServiceScopeFactory scopes)
    : RevalidatingServerAuthenticationStateProvider(loggers)
{
    protected override TimeSpan RevalidationInterval => TimeSpan.FromSeconds(30);

    protected override async Task<bool> ValidateAuthenticationStateAsync(
        AuthenticationState authenticationState,
        CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<GameDbContext>();

        return await AdminSessionCheck.IsCurrentAsync(db, authenticationState.User, cancellationToken);
    }
}
