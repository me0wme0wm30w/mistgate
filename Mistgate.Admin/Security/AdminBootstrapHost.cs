using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Mistgate.Config;
using Mistgate.Domain.Admin;
using Mistgate.Persistence;

namespace Mistgate.Admin.Security;

/// <summary>
/// At boot: writes the local stop token file, and while the admin panel is enabled and no admin account exists, writes
/// the one-time setup token to the log (unless it was configured) so the operator can create the first owner.
/// </summary>
public sealed class AdminBootstrapHost(
    ServerConfig config,
    AdminStopToken stopToken,
    AdminSetupToken setupToken,
    IServiceScopeFactory scopes,
    ILogger<AdminBootstrapHost> log) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            stopToken.Ensure();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            log.LogWarning(exception, "admin: the stop token file {Path} could not be written", stopToken.FilePath);
        }

        if (!config.Admin.Enabled)
        {
            return;
        }

        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<GameDbContext>();
        if (await db.Set<AdminAccount>().AnyAsync(cancellationToken))
        {
            return;
        }

        if (setupToken.Configured)
        {
            log.LogWarning("admin: no admin account yet; create the first owner with the configured setup token");
            return;
        }

        log.LogWarning("admin: no admin account yet; first-run setup token: {Token}", setupToken.Current);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
