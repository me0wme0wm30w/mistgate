using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Mistgate.Game.Runtime;
using Mistgate.Game.Stats;
using Mistgate.Game.World;
using Mistgate.Net;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Game.Combat.Totems;

/// <summary>
/// Totems and ground effects of passives of SpecialAbilityType 4 (SpecialAbilityValue01 / 02 = SKILL_ATTACK rows that raise
/// them, <see cref="TotemPlans"/>): raised in the owner's zone, they strike their attack chain on the 100 ms totem loop
/// (<see cref="TotemStrikeService"/>, in a scope of their own with the owner's session) while their owner lives, and
/// leave when their time runs out or their owner leaves the zone.
/// When the server starts draining every totem ends and the loop stops, so no strike, buff or reward lands after the
/// final save. Restart: transient; a standing totem ends as when its owner logs out.
/// </summary>
public sealed class PassiveTotemRegistry(
    StatTableRegistry tables,
    WorldService world,
    IServiceScopeFactory scopes,
    ServerDrainRegistry drain,
    TimeProvider time,
    ILogger<PassiveTotemRegistry> log)
{
    /// <summary>SKILL_PASSIVE.SpecialAbilityType of passives that raise totems and ground effects.</summary>
    public const int RaisesTotems = 4;

    private static readonly TimeSpan TickInterval = TimeSpan.FromMilliseconds(100);

    /// <summary>Totem uids live in their own range so they never collide with other entities.</summary>
    private long _nextUid = 8_000_000_000_000;

    private readonly ConcurrentDictionary<ulong, PassiveTotem> _live = new();
    private readonly ConcurrentDictionary<int, TotemPlan?> _plans = new();
    private int _started;

    public IReadOnlyCollection<PassiveTotem> Live => _live.Values.ToList();

    /// <summary>The plan a raise attack follows (null when it raises nothing known).</summary>
    public TotemPlan? Plan(int raiseAttackId) => _plans.GetOrAdd(raiseAttackId, id => TotemPlans.Build(tables, id));

    /// <summary>Raise the totems of a fired passive, at the opponent's spot when the plan aims there, else at the owner.</summary>
    public async Task RaiseAsync(PlayerEntity owner, ConditionalPassive passive, _vector3? opponentPosition)
    {
        if (passive.SpecialAbilityType != RaisesTotems || drain.Draining || world.FindZone(owner.ZoneUid) is not { } zone)
        {
            return;
        }

        var raises = new[] { passive.SpecialAbilityValue1, passive.SpecialAbilityValue2 }.Where(attackId => attackId > 0);

        foreach (var plan in raises.Select(Plan).OfType<TotemPlan>())
        {
            var anchor = plan.AtTarget && opponentPosition is not null ? opponentPosition : owner.Position;

            for (var i = 0; i < plan.Count; i++)
            {
                await PlaceAsync(zone, new PassiveTotem(NextUid(), owner, plan, anchor.Clone(), passive.Level, DateTime.UtcNow));
            }
        }

        StartTick();
    }

    /// <summary>Strike every step that fell due and remove the totems that are over (the totem loop; public for tests).</summary>
    public async Task StepAsync(DateTime now)
    {
        // once the server drains nothing more may land before the final save: every totem ends at once
        if (drain.Draining)
        {
            await EndAllAsync();
            return;
        }

        foreach (var totem in _live.Values.ToList())
        {
            try
            {
                await StepAsync(totem, now);
            }
            catch (Exception exception)
            {
                log.LogWarning(exception, "totems: step failed for {Uid}", totem.Uid);
            }
        }
    }

    private async Task EndAllAsync()
    {
        foreach (var totem in _live.Values.ToList())
        {
            await RemoveAsync(world.FindZone(totem.ZoneUid), totem);
        }
    }

    private ulong NextUid() => (ulong)Interlocked.Increment(ref _nextUid);

    private async Task PlaceAsync(Zone zone, PassiveTotem totem)
    {
        _live[totem.Uid] = totem;
        zone.Objects[AoiKey.Of(totem)] = totem;

        await AoiVisibility.RefreshEntityAsync(zone, totem);
    }

    private async Task StepAsync(PassiveTotem totem, DateTime now)
    {
        var owner = world.Find(totem.Owner.CharacterId);
        var zone = world.FindZone(totem.ZoneUid);

        var due = totem.TakeDue(now);
        // a dead owner's totem lets its steps pass without striking
        if (zone is not null && owner is { Hp: > 0 } && owner.ZoneUid == totem.ZoneUid && due.Count > 0)
        {
            await StrikeAsync(zone, totem, owner, due);
        }

        if (totem.Expired(now, owner))
        {
            await RemoveAsync(zone, totem);
        }
    }

    private async Task StrikeAsync(Zone zone, PassiveTotem totem, PlayerEntity owner, List<TotemStep> due)
    {
        await using var scope = scopes.CreateAsyncScope();

        // The strikes run as if the owner had sent a packet: an empty frame carries its session.
        var emptyFrame = new PacketFrame(0, 0, 0, 0, 0, ReadOnlyMemory<byte>.Empty);
        var context = new PacketContext(owner.Session, emptyFrame, scope.ServiceProvider, log);
        var strikes = scope.ServiceProvider.GetRequiredService<TotemStrikeService>();

        foreach (var step in due)
        {
            await strikes.StrikeAsync(context, zone, totem, owner, step);
        }
    }

    private async Task RemoveAsync(Zone? zone, PassiveTotem totem)
    {
        _live.TryRemove(totem.Uid, out _);

        if (zone is not null && zone.Objects.TryRemove(AoiKey.Of(totem), out _))
        {
            var (id, message) = totem.DisappearPacket(0);
            await zone.SendAllAsync(id, message);
        }
    }

    private void StartTick()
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

        while (await timer.WaitForNextTickAsync())
        {
            await StepAsync(DateTime.UtcNow);

            if (drain.Draining)
            {
                return;
            }
        }
    }
}
