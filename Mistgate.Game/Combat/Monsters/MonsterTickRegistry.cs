using Microsoft.Extensions.Logging;
using Google.Protobuf;
using Mistgate.Game.Buffs;
using Mistgate.Game.Combat.Spawning;
using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.Combat.Monsters;

/// <summary>
/// The 250 ms monster loop (started lazily on first zone use): for every watched zone and monster, body clean-up / respawn,
/// crowd control, the pending strike and the FSM step; then the packets go zone-wide, the strike's aftermath (attack buffs,
/// the struck player's defensive passives) takes effect and a player killed by the strike dies. Inert monsters
/// (<see cref="MonsterSpawnPoint.Inert"/>) only get the body clean-up. A monster killed by the damage its victim
/// reflected dies the way a buff kill does (<see cref="StrikeCasualtyRegistry"/>).
/// </summary>
public sealed class MonsterTickRegistry(
    MonsterZoneRegistry zones,
    MonsterSpawnRegistry spawns,
    MonsterStateMachineRegistry fsm,
    MonsterStrikeRegistry strikes,
    StrikeCasualtyRegistry casualties,
    BuffStateRegistry buffState,
    TimeProvider time,
    ILogger<MonsterTickRegistry> log)
{
    private static readonly TimeSpan TickInterval = TimeSpan.FromMilliseconds(250);

    /// <summary>Longest simulated step, so a stalled tick does not teleport monsters.</summary>
    private const double MaxStepSeconds = 1.0;

    private int _started;

    public void StartTick()
    {
        if (Interlocked.Exchange(ref _started, 1) == 1)
        {
            return;
        }

        _ = Task.Run(RunAsync);
    }

    private async Task RunAsync()
    {
        using var timer = new PeriodicTimer(TickInterval, time);
        var last = DateTime.UtcNow;

        while (await timer.WaitForNextTickAsync())
        {
            var now = DateTime.UtcNow;
            var deltaSeconds = (float)Math.Min(MaxStepSeconds, (now - last).TotalSeconds);
            last = now;

            foreach (var zone in zones.Zones)
            {
                // nobody watching: freeze the zone
                if (zone.Players.IsEmpty)
                {
                    continue;
                }

                foreach (var monster in zone.Monsters.Values.ToList())
                {
                    try
                    {
                        await StepAsync(zone, monster, now, deltaSeconds);
                    }
                    catch (Exception exception)
                    {
                        log.LogWarning(exception, "monsters: tick failed for {Uid}", monster.Uid);
                    }
                }
            }
        }
    }

    private async Task StepAsync(Zone zone, MonsterEntity monster, DateTime now, float deltaSeconds)
    {
        var outbox = new List<(PacketType Id, IMessage Msg)>();
        var aftermath = new StrikeAftermath();
        PlayerEntity? killedPlayer = null;
        var respawn = false;

        // stunned / knocked down
        var disabled = !monster.Dead && buffState.IsDisabled(BuffRegistry.Monster(monster.Uid));

        lock (monster)
        {
            if (monster.Dead)
            {
                respawn = MonsterSpawnRegistry.StepDead(zone, monster, now, outbox);
            }
            else if (disabled)
            {
                // crowd control interrupts the pending impact
                monster.StrikeAt = null;
            }
            else if (!monster.Spawn.Inert)
            {
                killedPlayer = strikes.StepStrike(zone, monster, now, outbox, aftermath);
                fsm.StepFsm(zone, monster, now, deltaSeconds, outbox);
            }
        }

        if (respawn && spawns.Create(zone, monster.Spawn) is { } fresh)
        {
            outbox.Add((PacketType.GameClientAppearNpc, fresh.ToAppear(created: true)));
        }

        foreach (var (id, message) in outbox)
        {
            await zone.SendAllAsync(id, message);
        }

        await strikes.ApplyAftermathAsync(zone, monster, aftermath);

        await casualties.SettleAsync(zone, monster, aftermath, killedPlayer);
    }
}
