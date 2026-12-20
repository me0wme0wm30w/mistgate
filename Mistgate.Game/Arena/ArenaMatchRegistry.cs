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

namespace Mistgate.Game.Arena;

/// <summary>
/// Live Arena matches, one per match instance (<see cref="IInstanceContest"/>), and who fights in which. PvP inside a
/// match (<see cref="Decide"/>): only standing fighters of opposite teams while a round's fight runs, free of alignment
/// consequences; the match forces the Match PK mode. A fighter who falls stays down until the next round
/// (<see cref="HoldsDown"/>); its killer's defeat count grows. A 1 s tick drives the phases (<see cref="ArenaFlowService"/>).
/// Restart: snapshot; a match comes back with its round, clock, round wins and fighters, inside its restored instance.
/// </summary>
public sealed class ArenaMatchRegistry(
    ArenaRulesRegistry rules,
    InstanceRegistry instances,
    PartyRegistry parties,
    IServiceScopeFactory scopes,
    TimeProvider time,
    ILogger<ArenaMatchRegistry> log) : IInstanceContest, ISnapshotState<List<SavedArenaMatch>>
{
    private static readonly TimeSpan TickInterval = TimeSpan.FromSeconds(1);

    private readonly ConcurrentDictionary<long, ArenaMatch> _matches = new();
    private readonly ConcurrentDictionary<long, ArenaMatch> _matchOf = new();
    private int _started;

    public string StateKey => "arena.matches";

    /// <summary>After the instances the matches run in.</summary>
    public int RestoreOrder => 1;

    public IEnumerable<ArenaMatch> Matches => _matches.Values;

    public ArenaMatch? Find(long matchUid) => _matches.GetValueOrDefault(matchUid);

    /// <summary>The match the character fights in (null = none).</summary>
    public ArenaMatch? Of(long characterId) => _matchOf.GetValueOrDefault(characterId);

    public List<SavedArenaMatch> Capture()
    {
        return _matches.Values
            .Select(match =>
            {
                lock (match)
                {
                    return SavedArenaMatch.Of(match);
                }
            })
            .ToList();
    }

    public Task RestoreAsync(List<SavedArenaMatch> snapshot)
    {
        foreach (var saved in snapshot)
        {
            if (rules.Find(saved.FieldId) is not { } field || instances.Find(saved.Uid) is not { } instance)
            {
                continue;
            }

            Track(saved.ToMatch(field), instance);
        }

        if (!_matches.IsEmpty)
        {
            StartTick();
        }

        return Task.CompletedTask;
    }

    /// <summary>A new match in its instance: its fighters are tracked and its party's teams are fixed until it ends.</summary>
    public void Start(ArenaMatch match, InstanceZone instance)
    {
        Track(match, instance);

        if (parties.Get(match.PartyUid) is { } party)
        {
            party.ContestUid = match.Uid;
        }

        StartTick();
    }

    /// <summary>The match is over and its instance closed: nobody fights in it any more, the party's teams are free again.</summary>
    public void Forget(ArenaMatch match)
    {
        _matches.TryRemove(match.Uid, out _);

        foreach (var fighter in match.Fighters)
        {
            _matchOf.TryRemove(new KeyValuePair<long, ArenaMatch>(fighter.CharacterId, match));
        }

        if (parties.Get(match.PartyUid) is { } party && party.ContestUid == match.Uid)
        {
            party.ContestUid = 0;
        }
    }

    /// <summary>A fighter left the match for good: it no longer fights in it.</summary>
    public void Release(ArenaMatch match, long characterId) =>
        _matchOf.TryRemove(new KeyValuePair<long, ArenaMatch>(characterId, match));

    /// <summary>The character fell in the running round of its match: no revival until the next round.</summary>
    public bool HoldsDown(long characterId)
    {
        if (Of(characterId) is not { } match)
        {
            return false;
        }

        lock (match)
        {
            return match.Phase != ArenaPhase.Closing && match.Find(characterId) is { Down: true, Left: false };
        }
    }

    /// <summary>
    /// The Arena rule between two players of a zone: inside a match only standing enemies hit each other, during a fight;
    /// a fighter and an outsider never. Null when neither fights in this zone's match.
    /// </summary>
    public PvpHitKind? Decide(Zone zone, long attackerId, long targetId)
    {
        var attackerMatch = InZone(zone, attackerId);
        var targetMatch = InZone(zone, targetId);

        if (attackerMatch is null && targetMatch is null)
        {
            return null;
        }

        if (attackerMatch != targetMatch || attackerMatch is null)
        {
            return PvpHitKind.Denied;
        }

        lock (attackerMatch)
        {
            return attackerMatch.AreEnemies(attackerId, targetId) ? PvpHitKind.Free : PvpHitKind.Denied;
        }
    }

    /// <summary>The character fights in the match of this zone (its PK mode is forced to Match).</summary>
    public bool Fights(Zone zone, long characterId) => InZone(zone, characterId) is not null;

    /// <summary>A player died: a fighter of a running fight goes down, its enemy killer scores a defeat.</summary>
    public async Task OnPlayerDiedAsync(Zone zone, PlayerEntity victim, int attackerType, ulong attackerUid)
    {
        if (InZone(zone, victim.CharacterId) is not { } match)
        {
            return;
        }

        lock (match)
        {
            if (match.Phase != ArenaPhase.Fighting || match.Find(victim.CharacterId) is not { Down: false } fallen)
            {
                return;
            }

            fallen.Down = true;

            var killer = attackerType == EntityTypes.User ? match.Find((long)attackerUid) : null;
            if (killer is not null && killer.Team != fallen.Team)
            {
                killer.Kills++;
            }
        }

        using var scope = scopes.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ArenaFlowService>().OnFallenAsync(match, UnixTime.Now);
    }

    public Task OnEnteredAsync(PacketContext ctx, PlayerEntity player, InstanceZone instance)
    {
        if (Find(instance.Uid) is not { } match || match.Find(player.CharacterId) is null)
        {
            return Task.CompletedTask;
        }

        return ctx.Services.GetRequiredService<ArenaFlowService>().ShowAsync(ctx, match);
    }

    /// <summary>An Arena has no monsters to fight; a death changes nothing.</summary>
    public Task OnMonsterKilledAsync(InstanceZone instance, MonsterEntity monster) => Task.CompletedTask;

    /// <summary>One phase step of every match at <paramref name="now"/> (unix seconds; the tick passes the clock).</summary>
    public async Task StepAsync(long now)
    {
        foreach (var match in _matches.Values.ToList())
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<ArenaFlowService>().StepAsync(match, now);
            }
            catch (Exception exception)
            {
                log.LogWarning(exception, "arena {Uid}: step failed", match.Uid);
            }
        }
    }

    private ArenaMatch? InZone(Zone zone, long characterId) =>
        Of(characterId) is { } match && match.Uid == zone.Uid ? match : null;

    private void Track(ArenaMatch match, InstanceZone instance)
    {
        instance.Contest = this;
        _matches[match.Uid] = match;

        foreach (var fighter in match.Fighters.Where(fighter => !fighter.Left))
        {
            _matchOf[fighter.CharacterId] = match;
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
