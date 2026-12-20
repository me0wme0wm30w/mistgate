using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Mistgate.Game.Combat;
using Mistgate.Game.World;

namespace Mistgate.Game.Duel;

/// <summary>
/// Watches the running duels: every second the duels whose time is up end without a winner and the ring is checked
/// (<see cref="DuelRingService"/>); a duelist who leaves its zone or the game forfeits; a duelist who dies to anyone but
/// its opponent ends the duel without a winner. The work is done by <see cref="DuelService"/> in a scope of its own.
/// Restart: transient (duels themselves do not survive a restart).
/// </summary>
public sealed class DuelWatchRegistry(DuelRegistry duels, IServiceScopeFactory scopes, TimeProvider time, ILogger<DuelWatchRegistry> log)
{
    private static readonly TimeSpan TickInterval = TimeSpan.FromSeconds(1);

    private readonly SemaphoreSlim _tickLock = new(1, 1);
    private int _started;

    /// <summary>Start the clock (idempotent; started by the first duel).</summary>
    public void Start()
    {
        if (Interlocked.Exchange(ref _started, 1) == 0)
        {
            _ = Task.Run(RunAsync);
        }
    }

    /// <summary>
    /// One clock step: every duel whose time is up at <paramref name="now"/> ends without a winner, the others check
    /// their ring.
    /// </summary>
    public async Task TickAsync(DateTime now)
    {
        if (!await _tickLock.WaitAsync(0))
        {
            return;
        }

        try
        {
            foreach (var characterId in duels.Expired(now))
            {
                await WithDuelsAsync(service => service.DrawAsync(characterId));
            }

            foreach (var duel in duels.Running)
            {
                await InScopeAsync<DuelRingService>(ring => ring.CheckAsync(duel, now));
            }
        }
        finally
        {
            _tickLock.Release();
        }
    }

    /// <summary>The player left its zone or the game: a running duel is lost.</summary>
    public Task OnPlayerLeftAsync(PlayerEntity player)
    {
        if (!duels.InDuel(player.CharacterId))
        {
            return Task.CompletedTask;
        }

        return WithDuelsAsync(service => service.ForfeitAsync(player));
    }

    /// <summary>The attacker (entity type / uid) is the duel opponent of <paramref name="characterId"/>.</summary>
    public bool IsOpponent(long characterId, int attackerType, ulong attackerUid) =>
        attackerType == EntityTypes.User && duels.Opponent(characterId) == (long)attackerUid;

    /// <summary>A blow of <paramref name="winner"/> brought its duel opponent <paramref name="loser"/> down.</summary>
    public Task OnDecidedAsync(PlayerEntity winner, PlayerEntity loser) =>
        WithDuelsAsync(service => service.FinishAsync(winner, loser));

    /// <summary>
    /// The player died to <paramref name="killerId"/> (0 for a monster): unless its opponent decided the duel, the duel
    /// ends without a winner.
    /// </summary>
    public Task OnPlayerDiedAsync(PlayerEntity victim, long killerId)
    {
        var opponent = duels.Opponent(victim.CharacterId);
        if (opponent is null || opponent == killerId)
        {
            return Task.CompletedTask;
        }

        return WithDuelsAsync(service => service.DrawAsync(victim.CharacterId));
    }

    private Task WithDuelsAsync(Func<DuelService, Task<bool>> work) => InScopeAsync<DuelService>(work);

    private async Task InScopeAsync<TService>(Func<TService, Task> work) where TService : notnull
    {
        await using var scope = scopes.CreateAsyncScope();

        await work(scope.ServiceProvider.GetRequiredService<TService>());
    }

    private async Task RunAsync()
    {
        using var timer = new PeriodicTimer(TickInterval, time);

        while (await timer.WaitForNextTickAsync())
        {
            try
            {
                await TickAsync(DateTime.UtcNow);
            }
            catch (Exception exception)
            {
                log.LogWarning(exception, "duel: clock tick failed");
            }
        }
    }
}
