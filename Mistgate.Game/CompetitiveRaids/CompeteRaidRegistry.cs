using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Mistgate.Game.Combat;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Instances;
using Mistgate.Game.Party;
using Mistgate.Game.PlayerKill;
using Mistgate.Game.Runtime;
using Mistgate.Game.World;
using Mistgate.Net.Handling;

namespace Mistgate.Game.CompetitiveRaids;

/// <summary>
/// Live Competitive Raids, one per raid instance (<see cref="IInstanceContest"/>), and who plays in which. PvP inside a
/// raid (<see cref="Decide"/>): raiders of opposite teams while the boss is fought and during the reward time, free of
/// alignment consequences; the raid forces the Match PK mode. A raider defeating an enemy scores a PvP defeat; the
/// boss's death goes to <see cref="CompeteRaidFlowService"/>, and a 1 s tick drives the phases.
/// Restart: snapshot; a raid comes back with its phase clock, result and raiders inside its restored instance (a boss
/// still to be fought appears again).
/// </summary>
public sealed class CompeteRaidRegistry(
    CompeteRaidRulesRegistry rules,
    InstanceRegistry instances,
    PartyRegistry parties,
    IServiceScopeFactory scopes,
    TimeProvider time,
    ILogger<CompeteRaidRegistry> log) : IInstanceContest, ISnapshotState<List<SavedCompeteRaid>>
{
    private static readonly TimeSpan TickInterval = TimeSpan.FromSeconds(1);

    private readonly ConcurrentDictionary<long, CompeteRaid> _raids = new();
    private readonly ConcurrentDictionary<long, CompeteRaid> _raidOf = new();
    private int _started;

    public string StateKey => "competeraid.raids";

    /// <summary>After the instances the raids run in.</summary>
    public int RestoreOrder => 1;

    public IEnumerable<CompeteRaid> Raids => _raids.Values;

    public CompeteRaid? Find(long raidUid) => _raids.GetValueOrDefault(raidUid);

    /// <summary>The raid the character plays in (null = none).</summary>
    public CompeteRaid? Of(long characterId) => _raidOf.GetValueOrDefault(characterId);

    public List<SavedCompeteRaid> Capture()
    {
        return _raids.Values
            .Select(raid =>
            {
                lock (raid)
                {
                    return SavedCompeteRaid.Of(raid);
                }
            })
            .ToList();
    }

    public Task RestoreAsync(List<SavedCompeteRaid> snapshot)
    {
        foreach (var saved in snapshot)
        {
            if (rules.Find(saved.DungeonId) is not { } def || instances.Find(saved.Uid) is not { } instance)
            {
                continue;
            }

            Track(saved.ToRaid(def), instance);
        }

        if (!_raids.IsEmpty)
        {
            StartTick();
        }

        return Task.CompletedTask;
    }

    /// <summary>A new raid in its instance: its raiders are tracked and its party's teams are fixed until it ends.</summary>
    public void Start(CompeteRaid raid, InstanceZone instance)
    {
        Track(raid, instance);

        if (parties.Get(raid.PartyUid) is { } party)
        {
            party.ContestUid = raid.Uid;
        }

        StartTick();
    }

    /// <summary>The raid is over and its instance closed: the party's teams are free again.</summary>
    public void Forget(CompeteRaid raid)
    {
        _raids.TryRemove(raid.Uid, out _);

        foreach (var raider in raid.Raiders)
        {
            Release(raid, raider.CharacterId);
        }

        if (parties.Get(raid.PartyUid) is { } party && party.ContestUid == raid.Uid)
        {
            party.ContestUid = 0;
        }
    }

    /// <summary>A raider left the raid for good: it no longer plays in it.</summary>
    public void Release(CompeteRaid raid, long characterId) =>
        _raidOf.TryRemove(new KeyValuePair<long, CompeteRaid>(characterId, raid));

    /// <summary>
    /// The raid rule between two players of a zone: raiders of opposite teams fight while the raid is contested; a
    /// raider and an outsider never. Null when neither plays in this zone's raid.
    /// </summary>
    public PvpHitKind? Decide(Zone zone, long attackerId, long targetId)
    {
        var attackerRaid = InZone(zone, attackerId);
        var targetRaid = InZone(zone, targetId);

        if (attackerRaid is null && targetRaid is null)
        {
            return null;
        }

        if (attackerRaid != targetRaid || attackerRaid is null)
        {
            return PvpHitKind.Denied;
        }

        lock (attackerRaid)
        {
            return attackerRaid.AreEnemies(attackerId, targetId) ? PvpHitKind.Free : PvpHitKind.Denied;
        }
    }

    /// <summary>The character plays in the raid of this zone (its PK mode is forced to Match).</summary>
    public bool Fights(Zone zone, long characterId) => InZone(zone, characterId) is not null;

    /// <summary>A raider died: its enemy killer scores a PvP defeat (the fallen revives as usual).</summary>
    public Task OnPlayerDiedAsync(Zone zone, PlayerEntity victim, int attackerType, ulong attackerUid)
    {
        if (attackerType != EntityTypes.User || InZone(zone, victim.CharacterId) is not { } raid)
        {
            return Task.CompletedTask;
        }

        lock (raid)
        {
            if (raid.AreEnemies((long)attackerUid, victim.CharacterId) && raid.Find((long)attackerUid) is { } killer)
            {
                killer.PvpKills++;
            }
        }

        return Task.CompletedTask;
    }

    public Task OnEnteredAsync(PacketContext ctx, PlayerEntity player, InstanceZone instance)
    {
        if (Find(instance.Uid) is not { } raid || raid.Find(player.CharacterId) is null)
        {
            return Task.CompletedTask;
        }

        return ctx.Services.GetRequiredService<CompeteRaidFlowService>().ShowAsync(ctx, raid);
    }

    public async Task OnMonsterKilledAsync(InstanceZone instance, MonsterEntity monster)
    {
        if (Find(instance.Uid) is not { } raid)
        {
            return;
        }

        using var scope = scopes.CreateScope();
        var flow = scope.ServiceProvider.GetRequiredService<CompeteRaidFlowService>();
        await flow.OnMonsterKilledAsync(raid, monster, UnixTime.Now);
    }

    /// <summary>One phase step of every raid at <paramref name="now"/> (unix seconds; the tick passes the clock).</summary>
    public async Task StepAsync(long now)
    {
        foreach (var raid in _raids.Values.ToList())
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<CompeteRaidFlowService>().StepAsync(raid, now);
            }
            catch (Exception exception)
            {
                log.LogWarning(exception, "compete raid {Uid}: step failed", raid.Uid);
            }
        }
    }

    private CompeteRaid? InZone(Zone zone, long characterId) =>
        Of(characterId) is { } raid && raid.Uid == zone.Uid ? raid : null;

    private void Track(CompeteRaid raid, InstanceZone instance)
    {
        instance.Contest = this;
        _raids[raid.Uid] = raid;

        foreach (var raider in raid.Raiders.Where(raider => !raider.Left))
        {
            _raidOf[raider.CharacterId] = raid;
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
            await StepAsync(UnixTime.Now);
        }
    }
}
