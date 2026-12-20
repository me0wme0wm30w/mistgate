using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Mistgate.Game.DeadValley;

/// <summary>
/// Ends the Dead Valley battles of fighters who were not there when their battle time ran out (logged out, left the
/// valley another way): <see cref="GraceSeconds"/> after a battle is over, every fighter still in it is finished with its
/// score, log entry and rewards and its ended valley stay is closed (<see cref="DeadValleyAwayService"/>), so nobody away
/// keeps an ended battle alive.
/// Fighters in the valley at the end are finished by their stay's exit time first. Checked every
/// <see cref="CheckSeconds"/> from server start, whether or not anyone is online.
/// Restart: nothing of its own; the battles come back from DeadValleyBattleRegistry and are checked again.
/// </summary>
public sealed class DeadValleyBattleEndRegistry(
    DeadValleyBattleRegistry battles,
    IServiceScopeFactory scopes,
    TimeProvider time,
    ILogger<DeadValleyBattleEndRegistry> log)
{
    /// <summary>How long after its battle is over a fighter still in it is finished without being there.</summary>
    public const int GraceSeconds = 30;

    private const int CheckSeconds = 5;

    private int _started;

    /// <summary>Start the check (idempotent).</summary>
    public void Start()
    {
        if (Interlocked.Exchange(ref _started, 1) == 1)
        {
            return;
        }

        _ = Task.Run(RunAsync);
    }

    /// <summary>Finish every fighter whose battle was over <see cref="GraceSeconds"/> before <paramref name="now"/>.</summary>
    public async Task SweepAsync(long now)
    {
        foreach (var characterId in battles.Overdue(now - GraceSeconds))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<DeadValleyAwayService>().FinishAsync(characterId);

                log.LogInformation("dead valley: battle of {Character} finished while away", characterId);
            }
            catch (Exception exception)
            {
                log.LogWarning(exception, "dead valley: finishing the battle of {Character} failed", characterId);
            }
        }
    }

    private async Task RunAsync()
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(CheckSeconds), time);
        while (await timer.WaitForNextTickAsync())
        {
            await SweepAsync(UnixTime.Now);
        }
    }
}
