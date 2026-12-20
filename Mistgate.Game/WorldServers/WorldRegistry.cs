using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Mistgate.Cluster;
using Mistgate.Config;
using Mistgate.Game.Cluster;
using Mistgate.Game.World;
using Mistgate.GameData;
using Mistgate.Net;

namespace Mistgate.Game.WorldServers;

/// <summary>
/// The worlds this process serves (ServerConfig.Worlds) and who plays where.
/// <list type="bullet">
/// <item>Zone keys: an open-world stage runs one zone per world (<see cref="ZoneUid"/>); cross-server stages
/// (STAGE.IsConquestServer, stage types Conquer/ServerVisit/BattleField, ServerConfig.CrossServerStages) run one zone shared
/// by every world, like the official Domination server.</item>
/// <item>Visits: a character on an expedition / on the Domination server plays on another world than its home world
/// (<see cref="PlayWorldOf"/>) until it returns.</item>
/// <item>Transits: after an expedition/conquer start, a return or a server transfer the client reconnects to the Gateway
/// (ip/port in the reply) and authenticates again; the pending transit tells the new session its world.</item>
/// </list>
/// Cluster: transits live in the cluster store (the Gateway of another node picks them up); a visit to a world hosted by another node
/// is handed over through the store too and adopted by that node when the character arrives (<see cref="AdoptVisitAsync"/>), so
/// visits are kept by the node the character plays on. Remote populations come from Game.Cluster.ClusterLoadRegistry.
/// Restart: transient; a visit is bound to its connection and ends with it, as on a disconnect.
/// </summary>
public sealed class WorldRegistry(ServerConfig config, GameTables data, IServiceScopeFactory scopes, ClusterTopologyRegistry topology,
    IClusterStore store, ClusterLoadRegistry load, TimeProvider time, ILogger<WorldRegistry> log)
{
    /// <summary>Zone uid stride per world: stage ids stay below 1e9, instance uids start at 1e12 (InstanceRegistry.UidBase).</summary>
    public const long WorldZoneStride = 1_000_000_000;

    /// <summary>How long a reconnect may take after a transit was issued.</summary>
    public const int TransitSeconds = 300;

    /// <summary>World ids must stay below this so world * stride + stage stays below the instance uid range.</summary>
    private const int MaxWorldId = 1000;

    private const int StageTypeBattleField = 32;
    private const int StageTypeConquer = 249;
    private const int StageTypeServerVisit = 250;

    /// <summary>Store lifetime of a visit without a window.</summary>
    private const int OpenVisitTtlSeconds = 86400;

    // character -> visit (characters playing on this node)
    private readonly ConcurrentDictionary<long, WorldVisit> _visits = new();
    private readonly ConcurrentDictionary<int, bool> _crossStages = new();
    private IReadOnlyList<WorldSettings>? _worlds;
    private WorldVisitReturnClock? _returnClock;
    private object? _returnClockLock;

    // ---------------------------------------------------------------- worlds

    /// <summary>Configured worlds (deduplicated by id); a single world from WorldId/WorldName when none are configured.</summary>
    public IReadOnlyList<WorldSettings> All => _worlds ??= Resolve();

    /// <summary>The first configured world: new accounts land here and its zones keep the plain stage id as uid.</summary>
    public WorldSettings Default => All[0];

    public WorldSettings? Find(int worldId) => All.FirstOrDefault(w => w.Id == worldId);

    public bool IsWorld(int worldId) => Find(worldId) is not null;

    public bool IsConquerWorld(int worldId) => worldId == config.ConquerWorldId;

    /// <summary>Display name of a world (or the Domination server).</summary>
    public string NameOf(int worldId) =>
        IsConquerWorld(worldId) ? config.ConquerWorldName : Find(worldId)?.Name ?? $"World {worldId}";

    /// <summary>Gateway host of a world (WorldSettings.Host) or of the Domination server (the cross-server node in a cluster).</summary>
    public string HostOf(int worldId)
    {
        if (IsConquerWorld(worldId))
        {
            return topology.ConquerHost;
        }

        return Find(worldId) is { Host.Length: > 0 } world ? world.Host : config.PublicHost;
    }

    public int PortOf(int worldId)
    {
        if (IsConquerWorld(worldId))
        {
            return topology.ConquerPort;
        }

        return Find(worldId) is { Port: > 0 } world ? world.Port : config.GatewayPort;
    }

    /// <summary>Players playing on a world on the other nodes of the cluster (0 on a single node).</summary>
    public int RemoteOnline(int worldId) => load.RemoteOnline(worldId);

    /// <summary>Numeric region id (_ServerChangeInfo.regionid): configured, else the 1-based position of the region tag.</summary>
    public int RegionIdOf(WorldSettings settings)
    {
        if (settings.RegionId > 0)
        {
            return settings.RegionId;
        }

        var region = RegionOf(settings);
        var position = config.Regions.FindIndex(r => r.Equals(region, StringComparison.OrdinalIgnoreCase));

        return Math.Max(0, position) + 1;
    }

    public string RegionOf(WorldSettings settings) =>
        settings.Region.Length > 0 ? settings.Region : DefaultRegion;

    /// <summary>Region of a world configured without one: the first of ServerConfig.Regions.</summary>
    private string DefaultRegion => config.Regions.FirstOrDefault() ?? "";

    public bool SameRegion(int worldId, int otherWorldId) =>
        Find(worldId) is { } first
        && Find(otherWorldId) is { } second
        && RegionOf(first).Equals(RegionOf(second), StringComparison.OrdinalIgnoreCase);

    /// <summary>The world a connection plays on: its selected/transit world, else the default world.</summary>
    public int WorldOf(Session session) =>
        session.WorldId is { } worldId && (IsWorld(worldId) || IsConquerWorld(worldId)) ? worldId : Default.Id;

    private List<WorldSettings> Resolve()
    {
        var worlds = new List<WorldSettings>();

        foreach (var world in config.Worlds)
        {
            var invalidId = world.Id <= 0 || world.Id >= MaxWorldId || world.Id == config.ConquerWorldId;
            if (invalidId || worlds.Any(w => w.Id == world.Id))
            {
                continue;
            }

            if (world.Name.Length == 0)
            {
                world.Name = $"World {world.Id}";
            }

            worlds.Add(world);
        }

        if (worlds.Count == 0)
        {
            worlds.Add(new WorldSettings
            {
                Id = WorldSettings.DefaultId,
                Name = WorldSettings.DefaultName,
                Region = DefaultRegion,
                Recommend = true,
            });
        }

        log.LogInformation("worlds: {Worlds} (domination server {Conquer})",
            string.Join(", ", worlds.Select(w => $"{w.Id}:{w.Name}[{RegionOf(w)}]")), config.ConquerWorldId);

        return worlds;
    }

    // ---------------------------------------------------------------- zones

    /// <summary>
    /// True for stages shared by every world: STAGE.IsConquestServer = 1 (Domination server maps: [Domination] Sabuk Castle,
    /// Sabuk siege rounds...), EStageType Conquer (249) / ServerVisit (250) / BattleField (32), plus ServerConfig.CrossServerStages.
    /// </summary>
    public bool IsCrossServerStage(int stageId) => _crossStages.GetOrAdd(stageId, IsCrossServerStageUncached);

    private bool IsCrossServerStageUncached(int stageId)
    {
        if (config.CrossServerStages.Contains(stageId))
        {
            return true;
        }

        var row = data.Table("STAGE").Find("StageID", stageId);
        if (row is null)
        {
            return false;
        }

        return row.Int("IsConquestServer") == 1
            || row.Int("StageType") is StageTypeBattleField or StageTypeConquer or StageTypeServerVisit;
    }

    /// <summary>
    /// Zone uid of an open-world stage on a world. Default world and cross-server stages: the stage id (what the client is
    /// told for a single-world server); other worlds: world * 1e9 + stage. The uid goes out as WARP_START/READY zone uid.
    /// </summary>
    public long ZoneUid(int worldId, int stageId)
    {
        if (IsCrossServerStage(stageId) || worldId == Default.Id || worldId <= 0)
        {
            return stageId;
        }

        return worldId * WorldZoneStride + stageId;
    }

    // ---------------------------------------------------------------- visits

    public WorldVisit? VisitOf(long characterId) => _visits.GetValueOrDefault(characterId);

    public IEnumerable<WorldVisit> Visits => _visits.Values;

    /// <summary>The world whose zones a character is in: the visited world, else its home world.</summary>
    public int PlayWorldOf(long characterId, int homeWorldId) => VisitOf(characterId)?.TargetWorldId ?? homeWorldId;

    /// <summary>Visitors bound for a world: the ones kept here plus, in a cluster, the ones the other nodes reported.</summary>
    public int VisitorCount(int targetWorldId, TransServerType kind)
    {
        var local = _visits.Values.Count(v => v.TargetWorldId == targetWorldId && v.Kind == kind);

        return local + load.RemoteVisitors(targetWorldId, kind);
    }

    /// <summary>
    /// A character leaves for another world. The visit is kept here when this node hosts the target world (always on a single node);
    /// in a cluster it is also put in the store, where the target world's node adopts it on arrival.
    /// </summary>
    public async Task BeginVisitAsync(WorldVisit visit)
    {
        if (topology.HostsPlayWorld(visit.TargetWorldId))
        {
            _visits[visit.CharacterId] = visit;
            StartTick();
        }

        if (topology.Clustered)
        {
            await store.SetAsync(ClusterKeys.Visit(visit.CharacterId), ClusterCodec.Encode(visit), VisitTtl(visit));
        }

        log.LogInformation("worlds: character {Character} {Kind} {Home} -> {Target} until {End}",
            visit.CharacterId, visit.Kind, visit.HomeWorldId, visit.TargetWorldId, visit.EndsAt);
    }

    /// <summary>The visit of an arriving character: kept here, else (cluster) handed over by the departure node through the store.</summary>
    public async Task<WorldVisit?> AdoptVisitAsync(long characterId)
    {
        if (VisitOf(characterId) is { } kept)
        {
            return kept;
        }

        if (!topology.Clustered)
        {
            return null;
        }

        var visit = ClusterCodec.Decode<WorldVisit>(await store.GetAsync(ClusterKeys.Visit(characterId)));
        if (visit is null || !topology.HostsPlayWorld(visit.TargetWorldId))
        {
            return null;
        }

        _visits[characterId] = visit;
        StartTick();

        log.LogInformation("worlds: adopted the {Kind} visit of {Character} to world {Target}",
            visit.Kind, characterId, visit.TargetWorldId);

        return visit;
    }

    public async Task<WorldVisit?> EndVisitAsync(long characterId)
    {
        if (!_visits.TryRemove(characterId, out var ended))
        {
            return null;
        }

        if (topology.Clustered)
        {
            await store.DeleteAsync(ClusterKeys.Visit(characterId));
        }

        return ended;
    }

    /// <summary>The store copy of a visit outlives its window by the reconnect grace (no window: a day).</summary>
    private static TimeSpan VisitTtl(WorldVisit visit)
    {
        var now = UnixTime.Now;
        var seconds = visit.EndsAt > now ? visit.EndsAt - now + TransitSeconds : OpenVisitTtlSeconds;

        return TimeSpan.FromSeconds(seconds);
    }

    /// <summary>Bind a visit to the session the character arrived on; closing that session ends the visit (sent home).</summary>
    public void BindSession(WorldVisit visit, Session session)
    {
        visit.SessionId = session.Id;
        session.Closed += OnSessionClosed;
    }

    /// <summary>Session.Closed is an event, so this must be async void: every exception is caught here.</summary>
    private async void OnSessionClosed(Session session)
    {
        try
        {
            session.Closed -= OnSessionClosed;
            await AbandonVisitsAsync(session);
        }
        catch (Exception exception)
        {
            log.LogWarning(exception, "worlds: ending the visits of session {Session} failed", session.Id);
        }
    }

    private async Task AbandonVisitsAsync(Session session)
    {
        var visits = _visits.Values.Where(v => v.SessionId == session.Id).ToList();

        foreach (var visit in visits)
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<ServerTravelService>().AbandonAsync(visit);
            }
            catch (Exception exception)
            {
                log.LogWarning(exception, "worlds: ending the visit of {Character} failed", visit.CharacterId);
            }
        }
    }

    /// <summary>
    /// A player died: an expedition visitor loses a life (GAME_CLIENT_SERVER_EXPEDITION_LIFE_UPDATE); with none left
    /// (CLASS.ServerVisitLifeCount) it is sent home.
    /// </summary>
    public async Task OnPlayerDiedAsync(PlayerEntity victim)
    {
        if (VisitOf(victim.CharacterId) is not { Kind: TransServerType.Expedition } visit)
        {
            return;
        }

        try
        {
            using var scope = scopes.CreateScope();
            await scope.ServiceProvider.GetRequiredService<ServerTravelService>().OnDeathAsync(visit.CharacterId);
        }
        catch (Exception exception)
        {
            log.LogWarning(exception, "worlds: expedition life of {Character} failed", visit.CharacterId);
        }
    }

    // ---------------------------------------------------------------- transits

    /// <summary>Hand the account a pending reconnect (cluster store: in memory on a single node, shared by every node in a cluster).</summary>
    public Task IssueTransitAsync(WorldTransit transit) =>
        store.SetAsync(
            ClusterKeys.Transit(transit.AccountId),
            ClusterCodec.Encode(transit),
            TimeSpan.FromSeconds(TransitSeconds));

    /// <summary>The pending reconnect of an account (null = none / expired).</summary>
    public async Task<WorldTransit?> TransitOfAsync(long accountId) =>
        Live(ClusterCodec.Decode<WorldTransit>(await store.GetAsync(ClusterKeys.Transit(accountId))));

    public async Task<WorldTransit?> TakeTransitAsync(long accountId) =>
        Live(ClusterCodec.Decode<WorldTransit>(await store.TakeAsync(ClusterKeys.Transit(accountId))));

    /// <summary>Starts the 1 s clock that sends home visitors whose window ended (idempotent).</summary>
    private void StartTick()
    {
        var clock = LazyInitializer.EnsureInitialized(ref _returnClock, ref _returnClockLock,
            () => new WorldVisitReturnClock(_visits, scopes, time, log));

        clock.Start();
    }

    private static WorldTransit? Live(WorldTransit? transit) =>
        transit is not null && transit.IssuedAt + TransitSeconds >= UnixTime.Now ? transit : null;
}
