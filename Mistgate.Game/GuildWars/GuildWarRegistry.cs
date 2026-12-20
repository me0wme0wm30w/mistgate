using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Mistgate.Config;
using Mistgate.Game.Cluster;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Objects;
using Mistgate.Game.Runtime;
using Mistgate.Game.World;
using Mistgate.GameData;

namespace Mistgate.Game.GuildWars;

/// <summary>
/// Shared state of the scheduled guild wars:
/// <list type="bullet">
/// <item>the calendar (<see cref="GuildWarSchedule"/> from the client tables) plus operator overrides (<see cref="Force"/>:
/// GM /war commands and ServerConfig.Developer.GuildWarForceStart);</item>
/// <item>a 1 s clock (started lazily by the first world entry, <see cref="Start"/>) that detects phase changes of every site and
/// runs them in a scope (GuildWarService.OnPhaseAsync: open battlefields, start / end the fight, settle results) and
/// ticks the battles (territory capture, respawns, end of time, moving everyone out after the result time: GuildWarService.TickAsync);</item>
/// <item>the live battlefields (<see cref="GuildWarBattle"/>) and who is assigned to which one, so NOTIFY_WARP_READY / END_LOADING
/// resolve a battlefield stage to the right instance zone (Game.Instances.InstanceRegistry asks <see cref="ZoneUidFor"/>).</item>
/// </list>
/// Restart: snapshot; operator overrides and called-off cycles come back, and a battle reopened by the clock after the
/// restart takes over its saved scores (objectives start over). Settled results are in the database.
/// </summary>
public sealed class GuildWarRegistry(
    GameTables data,
    ServerConfig config,
    WorldService world,
    MonsterAiRegistry monsters,
    WorldObjectRegistry objects,
    ClusterTopologyRegistry topology,
    IServiceScopeFactory scopes,
    ILogger<GuildWarRegistry> log) : ISnapshotState<GuildWarSnapshot>
{
    /// <summary>First battlefield zone uid: above InstanceRegistry.UidBase instances (1e12) and world zones.</summary>
    public const long ZoneUidBase = 5_000_000_000_000;

    private readonly GuildWarOverrides _overrides = new();
    private readonly ConcurrentDictionary<GuildWarSite, string> _seen = new();
    private readonly ConcurrentDictionary<long, GuildWarBattle> _battles = new();

    // character -> battle id
    private readonly ConcurrentDictionary<long, long> _assigned = new();

    // last closed battle per site (result screens)
    private readonly ConcurrentDictionary<GuildWarSite, GuildWarBattle> _last = new();

    // site -> cycle called off (siege without attacker, plunder king change)
    private readonly ConcurrentDictionary<GuildWarSite, long> _cancelled = new();

    /// <summary>The parsed seal list and the configured list it came from (a live settings change replaces the list).</summary>
    private Tuple<List<string>, HashSet<GuildWarSite>>? _sealed;
    private readonly SemaphoreSlim _tickLock = new(1, 1);
    private GuildWarSchedule? _schedule;
    private long _nextBattle;
    private int _started;

    // saved standings of battles running at the restart, taken over when the clock opens them again
    private readonly ConcurrentDictionary<GuildWarBattleScores, bool> _restoredScores = new();

    public string StateKey => "guildwars";

    public GuildWarSchedule Schedule => _schedule ??= new GuildWarSchedule(data, config);

    public IEnumerable<GuildWarSite> Sites => Schedule.Sites();

    public IEnumerable<GuildWarBattle> Battles => _battles.Values;

    // ---------------------------------------------------------------- calendar

    /// <summary>
    /// The phase a site is in now: an operator override when one runs, else the table schedule; flagged
    /// <see cref="GuildWarSegment.Sealed"/> / <see cref="GuildWarSegment.Cancelled"/> by the operator seal list and <see cref="Cancel"/>.
    /// </summary>
    public GuildWarSegment Current(GuildWarSite site, long? at = null)
    {
        var segment = Raw(site, at ?? UnixTime.Now);

        if (IsSealed(site))
        {
            segment = segment with { Sealed = true };
        }

        var cancellable = segment.Phase
            is not (GuildWarPhase.Idle or GuildWarPhase.Application or GuildWarPhase.AuctionExtension);
        if (cancellable && _cancelled.TryGetValue(site, out var cycle) && cycle == segment.Cycle)
        {
            segment = segment with { Cancelled = true };
        }

        return segment;
    }

    private GuildWarSegment Raw(GuildWarSite site, long now) =>
        _overrides.Running(site, now) ?? Schedule.Current(site, now);

    /// <summary>Call off the cycle of <paramref name="segment"/> (siege auction without attacker: status 4; plunder king change: status 3).</summary>
    public void Cancel(GuildWarSegment segment)
    {
        _cancelled[new GuildWarSite(segment.Kind, segment.SiteId)] = segment.Cycle;

        log.LogInformation(
            "guild war: {Kind} {Site} cycle {Cycle} called off",
            segment.Kind,
            segment.SiteId,
            segment.Cycle);
    }

    /// <summary>Strong points, dark altars and plunders sealed by the operator (ServerConfig.GuildWarSealedSites, "Kind:siteId").</summary>
    public bool IsSealed(GuildWarSite site)
    {
        var entries = config.GuildWarSealedSites;
        var cached = _sealed is { } known && ReferenceEquals(known.Item1, entries)
            ? known
            : _sealed = Tuple.Create(entries, GuildWarSealedSites.Parse(entries));

        return cached.Item2.Contains(site);
    }

    public GuildWarSegment Current(GuildWarKind kind, int siteId) => Current(new GuildWarSite(kind, siteId));

    /// <summary>The site's wire status now (<see cref="GuildWarStatus"/>).</summary>
    public int StatusOf(GuildWarKind kind, int siteId) => GuildWarStatus.Of(Current(kind, siteId));

    /// <summary>The site's wire status at <paramref name="at"/>.</summary>
    public int StatusAt(GuildWarSite site, long at) => GuildWarStatus.Of(Current(site, at));

    public long BattleStartOf(GuildWarKind kind, int siteId) => BattleStartOf(new GuildWarSite(kind, siteId));

    /// <summary>Battle start time to show for a site: the running/next forced battle, else the table's next battle.</summary>
    public long BattleStartOf(GuildWarSite site)
    {
        var current = Current(site);
        if (current.Phase != GuildWarPhase.Idle && current.BattleStart > 0)
        {
            return current.BattleStart;
        }

        return Schedule.NextBattle(site, UnixTime.Now);
    }

    /// <summary>
    /// Operator override: run <paramref name="phases"/> (phase, round, seconds) back to back from now, then fall back to the
    /// table schedule. Replaces any running override of the site.
    /// </summary>
    public GuildWarSegment Force(GuildWarSite site, IEnumerable<(GuildWarPhase Phase, int Round, long Seconds)> phases)
    {
        var segments = _overrides.Replace(site, phases, UnixTime.Now);
        Start();

        log.LogInformation("guild war: {Kind} {Site} forced: {Phases}", site.Kind, site.SiteId,
            string.Join(", ", segments.Select(s => $"{s.Phase} r{s.Round} {s.End - s.Start}s")));

        return segments.FirstOrDefault() ?? Current(site);
    }

    /// <summary>End the running override's current phase now (e.g. /war end: the battle stops, results are settled on the next tick).</summary>
    public bool CutCurrent(GuildWarSite site) => _overrides.Cut(site, UnixTime.Now, Schedule);

    /// <summary>Drop the override of a site (back to the table schedule).</summary>
    public bool ClearForce(GuildWarSite site) => _overrides.Clear(site);

    // ---------------------------------------------------------------- battles

    public GuildWarBattle? Find(long battleId) => _battles.GetValueOrDefault(battleId);

    public IEnumerable<GuildWarBattle> BattlesOf(GuildWarKind kind, int siteId = 0) =>
        _battles.Values.Where(b => b.Kind == kind && (siteId == 0 || b.SiteId == siteId));

    /// <summary>New battlefield instance zone of a stage (its own uid, no table spawns: objectives are spawned by the war).</summary>
    public (long BattleId, Zone Zone) CreateZone(int stageId)
    {
        var battleId = Interlocked.Increment(ref _nextBattle);
        var zone = world.CreateInstanceZone(ZoneUidBase + battleId, stageId);
        monsters.Adopt(zone);

        return (battleId, zone);
    }

    public long NewBattleId() => Interlocked.Increment(ref _nextBattle);

    public void Add(GuildWarBattle battle)
    {
        if (_restoredScores.Keys.FirstOrDefault(scores => scores.Matches(battle)) is { } saved)
        {
            saved.ApplyTo(battle);
            _restoredScores.TryRemove(saved, out _);
        }

        _battles[battle.Id] = battle;

        log.LogInformation(
            "guild war: battle {Id} {Kind} site {Site} round {Round} slot {Slot} stage {Stage} zone {Zone} ({Guilds} guilds)",
            battle.Id, battle.Kind, battle.SiteId, battle.Round,
            battle.Slot, battle.StageId, battle.Zone.Uid, battle.Guilds.Count);
    }

    /// <summary>Close a battlefield: free its members and, for an instance, its zone.</summary>
    public void Remove(GuildWarBattle battle)
    {
        if (!_battles.TryRemove(battle.Id, out _))
        {
            return;
        }

        _last[new GuildWarSite(battle.Kind, battle.SiteId)] = battle;

        var members = _assigned.Where(kv => kv.Value == battle.Id).Select(kv => kv.Key).ToList();
        foreach (var characterId in members)
        {
            _assigned.TryRemove(characterId, out _);
        }

        if (battle.Instanced)
        {
            monsters.Forget(battle.Zone.Uid);
            objects.Forget(battle.Zone.Uid);
            world.RemoveZone(battle.Zone.Uid);
        }

        log.LogInformation("guild war: battle {Id} {Kind} closed", battle.Id, battle.Kind);
    }

    /// <summary>The last closed battle of a site (its scores back the "last result" screens until the next one).</summary>
    public GuildWarBattle? LastOf(GuildWarKind kind, int siteId) => _last.GetValueOrDefault(new GuildWarSite(kind, siteId));

    /// <summary>The battlefield a character was let into (null = none).</summary>
    public GuildWarBattle? BattleOf(long characterId) =>
        _assigned.TryGetValue(characterId, out var battleId) ? _battles.GetValueOrDefault(battleId) : null;

    /// <summary>The battle running in a zone (instance battlefields and field fights).</summary>
    public GuildWarBattle? BattleIn(long zoneUid) => _battles.Values.FirstOrDefault(b => b.Zone.Uid == zoneUid);

    public void Assign(long characterId, GuildWarBattle battle) => _assigned[characterId] = battle.Id;

    public void Release(long characterId) => _assigned.TryRemove(characterId, out _);

    /// <summary>Instance zone uid of a character's battlefield for a stage (null = not on one).</summary>
    public long? ZoneUidFor(long characterId, int stageId) => ZoneFor(characterId, stageId)?.Uid;

    public Zone? ZoneFor(long characterId, int stageId) =>
        BattleOf(characterId) is { Instanced: true } battle && battle.StageId == stageId ? battle.Zone : null;

    // ---------------------------------------------------------------- clock

    /// <summary>
    /// Open the war calendar once and apply ServerConfig.Developer.GuildWarForceStart; true the first time only, when the
    /// clock (<see cref="GuildWarClockRegistry"/>) is to start. The clock settles results and writes them, so in a cluster it
    /// runs on the cross-server node only (Game.Cluster.ClusterTopologyRegistry.HostsCrossServer); its status pushes reach
    /// every node (GuildWarBroadcast).
    /// </summary>
    public bool Start()
    {
        if (!topology.HostsCrossServer || Interlocked.Exchange(ref _started, 1) == 1)
        {
            return false;
        }

        foreach (var entry in config.Developer.GuildWarForceStart.Distinct())
        {
            if (ParseForce(entry) is not { } forced)
            {
                log.LogWarning("guild war: bad GuildWarForceStart entry '{Entry}'", entry);
                continue;
            }

            // A forced run that was under way before a restart carries on as it was.
            if (!_overrides.Has(forced.Site))
            {
                Force(forced.Site, forced.Phases);
            }
        }

        log.LogInformation("guild war: clock started (content clock UTC{Offset:+0;-0}), sites: {Sites}",
            config.ContentClockUtcOffsetHours,
            string.Join(", ", Sites.Select(s => $"{s.Kind}:{s.SiteId}={Current(s).Phase}")));

        return true;
    }

    /// <summary>"Kind[:site[:round[:battleMinutes[:readyMinutes]]]]" -> override (<see cref="GuildWarForceEntry"/>).</summary>
    public (GuildWarSite Site, List<(GuildWarPhase, int, long)> Phases)? ParseForce(string entry) =>
        GuildWarForceEntry.Parse(entry, Sites);

    public GuildWarSnapshot Capture()
    {
        var cancelled = _cancelled.Select(entry => (entry.Key.Kind, entry.Key.SiteId, entry.Value)).ToList();
        var running = _battles.Values.Where(battle => !battle.Settled).ToList();

        // Standings restored but not reopened yet are kept for the next run.
        var battles = running
            .Select(GuildWarBattleScores.Of)
            .Concat(_restoredScores.Keys)
            .ToList();

        return new GuildWarSnapshot(_overrides.All(), cancelled, battles);
    }

    public Task RestoreAsync(GuildWarSnapshot snapshot)
    {
        _overrides.Restore(snapshot.Overrides, UnixTime.Now);

        foreach (var (kind, siteId, cycle) in snapshot.Cancelled)
        {
            _cancelled[new GuildWarSite(kind, siteId)] = cycle;
        }

        foreach (var scores in snapshot.Battles)
        {
            _restoredScores[scores] = true;
        }

        return Task.CompletedTask;
    }

    /// <summary>One clock step: phase transitions of every site, then the running battles.</summary>
    public async Task TickAsync(bool boot = false)
    {
        if (!await _tickLock.WaitAsync(0))
        {
            return;
        }

        try
        {
            var now = UnixTime.Now;

            foreach (var site in Sites.ToList())
            {
                await AdvanceSiteAsync(site, now, boot);
            }

            foreach (var battle in _battles.Values.ToList())
            {
                await RunScopedAsync(service => service.TickAsync(battle, now), $"battle {battle.Id} tick");
            }
        }
        finally
        {
            _tickLock.Release();
        }
    }

    private async Task AdvanceSiteAsync(GuildWarSite site, long now, bool boot)
    {
        var current = Current(site, now);
        var key = current.Key;

        var seenBefore = _seen.TryGetValue(site, out var previousKey);
        if (seenBefore && previousKey == key)
        {
            return;
        }

        _seen[site] = key;

        // After a restart only (re)open what is running; results of past phases were settled before (or are lost).
        if (boot && !seenBefore && current.Phase is not (GuildWarPhase.Ready or GuildWarPhase.Battle))
        {
            return;
        }

        await RunScopedAsync(service => service.OnPhaseAsync(current), $"{site.Kind}:{site.SiteId} -> {current.Phase}");
    }

    private async Task RunScopedAsync(Func<GuildWarService, Task> step, string what)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await step(scope.ServiceProvider.GetRequiredService<GuildWarService>());
        }
        catch (Exception exception)
        {
            log.LogWarning(exception, "guild war: {What} failed", what);
        }
    }
}
