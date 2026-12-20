using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Google.Protobuf;
using Mistgate.Game.Buffs;
using Mistgate.Game.Cluster;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Objects;
using Mistgate.Game.Party;
using Mistgate.Game.Rewards;
using Mistgate.Game.Stats;
using Mistgate.Game.Time;
using Mistgate.Game.WorldServers;
using Mistgate.GameData;
using Mistgate.Net;
using Mistgate.Protocol;

namespace Mistgate.Game.World;

/// <summary>
/// Live world state: zones and the players in them, plus visibility (appear/disappear) and movement broadcast.
/// Visibility is sector based (<see cref="AoiVisibility"/>): a player sees the entities in its own STAGE.BlockSize
/// sector and the 8 around it; crossing a sector border sends APPEAR/DISAPPEAR for what came into / left the view.
/// </summary>
public sealed class WorldService(ILogger<WorldService> log, IServiceProvider services)
{
    /// <summary>entity_type of a player in DISAPPEAR_ENTITY.</summary>
    public const int EntityTypeUser = 1;

    private readonly ConcurrentDictionary<long, Zone> _zones = new();
    private readonly ConcurrentDictionary<long, PlayerEntity> _byCharacter = new();

    private WorldRegistry? _worlds;
    private ClusterDeliveryRegistry? _delivery;
    private PresenceDirectoryRegistry? _directory;

    public PlayerEntity? Find(long characterId) => _byCharacter.GetValueOrDefault(characterId);

    /// <summary>Every player currently in the world (all zones).</summary>
    public IEnumerable<PlayerEntity> Online => _byCharacter.Values;

    /// <summary>Open-world zone of a stage on the default world (zone uid = stage id). Grid cell = STAGE.BlockSize.</summary>
    public Zone ZoneFor(int stageId) => ZoneFor(0, stageId);

    /// <summary>
    /// Open-world stages run as one shared zone per stage and world (uid from Game.WorldServers.WorldRegistry.ZoneUid: the stage
    /// id on the default world and for cross-server stages, world * 1e9 + stage otherwise), so players of different worlds
    /// only meet on cross-server stages. Grid cell = STAGE.BlockSize.
    /// </summary>
    public Zone ZoneFor(int worldId, int stageId)
    {
        var zoneUid = Worlds.ZoneUid(worldId, stageId);

        return _zones.GetOrAdd(zoneUid, id => new Zone(id, stageId, CellSizeOf(stageId))
        {
            WorldId = Worlds.IsCrossServerStage(stageId) ? 0 : worldId,
        });
    }

    /// <summary>Uid of the open-world zone of a stage on a world (without creating it).</summary>
    public long ZoneUidOf(int worldId, int stageId) => Worlds.ZoneUid(worldId, stageId);

    private WorldRegistry Worlds => _worlds ??= services.GetRequiredService<WorldRegistry>();

    /// <summary>Packets for players on other nodes of a cluster (does nothing on a single node).</summary>
    public ClusterDeliveryRegistry Delivery => _delivery ??= services.GetRequiredService<ClusterDeliveryRegistry>();

    private PresenceDirectoryRegistry Directory => _directory ??= services.GetRequiredService<PresenceDirectoryRegistry>();

    /// <summary>Live zones (open-world and instances).</summary>
    public IEnumerable<Zone> Zones => _zones.Values;

    /// <summary>The zone a player is in (null when it is between zones).</summary>
    public Zone? ZoneOf(PlayerEntity player) => _zones.GetValueOrDefault(player.ZoneUid);

    /// <summary>A live zone by uid (open-world zone = stage id, instance zone = Game.Instances uid).</summary>
    public Zone? FindZone(long zoneUid) => _zones.GetValueOrDefault(zoneUid);

    /// <summary>Instance zone (dungeon/raid/party instance): its own uid, independent of the stage's shared zone.</summary>
    public Zone CreateInstanceZone(long zoneUid, int stageId) =>
        _zones.GetOrAdd(zoneUid, id => new Zone(id, stageId, CellSizeOf(stageId)) { Instanced = true });

    /// <summary>Drop an (empty) instance zone. Open-world zones are never removed.</summary>
    public bool RemoveZone(long zoneUid) =>
        _zones.TryGetValue(zoneUid, out var zone) && zone.Instanced && _zones.TryRemove(zoneUid, out _);

    /// <summary>
    /// Put a player into a zone and exchange appear packets with everyone in view. A player coming from another zone stays
    /// findable throughout, so its per-player clocks (regeneration, buffs, exp booster) carry on.
    /// </summary>
    public async Task EnterAsync(PlayerEntity player, Zone zone)
    {
        var previous = Find(player.CharacterId);
        _byCharacter[player.CharacterId] = player;

        if (previous is not null)
        {
            await LeaveAsync(previous, reason: 0, zoneChange: true);
        }

        player.ZoneUid = zone.Uid;
        player.StageId = zone.StageId;
        zone.Players[player.CharacterId] = player;
        player.Session.Closed += OnSessionClosed;

        lock (zone.Aoi)
        {
            zone.Aoi.ViewOf(player.CharacterId).Known.Clear();
        }

        await PublishPresenceAsync(player);
        await SpawnMonstersAsync(player, zone);
        SpawnWorldObjects(zone);
        await LoadBuffsAsync(player, zone);

        await AoiVisibility.RefreshPlayerAsync(zone, player);

        StartResetClock(player);
        await NotifyPartyAsync(player);

        log.LogInformation("world: {Name} entered zone {Zone} ({Count} players, cell {Cell})",
            player.Name, zone.Uid, zone.Players.Count, zone.Aoi.CellSize);
    }

    /// <summary>Cluster presence directory (who plays where): nothing on a single node.</summary>
    private async Task PublishPresenceAsync(PlayerEntity player)
    {
        try
        {
            await Directory.PublishAsync(player);
        }
        catch (Exception exception)
        {
            log.LogWarning(exception, "world: presence of {Name} not published", player.Name);
        }
    }

    /// <summary>Spawns the zone's monsters on first use; the spawner shows the monsters in view to the newcomer.</summary>
    private async Task SpawnMonstersAsync(PlayerEntity player, Zone zone)
    {
        try
        {
            await services.GetRequiredService<MonsterAiRegistry>().OnPlayerEnteredAsync(player, zone);

            var shownMonsters = zone.Entities().Where(entity => entity is MonsterWorldEntity
                && entity.IsVisible
                && zone.Aoi.InView(player.Position, entity.Position));

            AoiVisibility.MarkKnown(zone, player, shownMonsters);
        }
        catch (Exception exception)
        {
            log.LogWarning(exception, "world: monster spawn for zone {Zone} failed", zone.Uid);
        }
    }

    /// <summary>Gather/world objects (ore, plants, chests, energy spots): spawned once per zone, shown by the AOI refresh.</summary>
    private void SpawnWorldObjects(Zone zone)
    {
        try
        {
            services.GetRequiredService<WorldObjectRegistry>().EnsureSpawned(zone);
        }
        catch (Exception exception)
        {
            log.LogWarning(exception, "world: object spawn for zone {Zone} failed", zone.Uid);
        }
    }

    /// <summary>Reloads buffs on login / drops stage-bound ones on a warp, then sends the full buff list.</summary>
    private async Task LoadBuffsAsync(PlayerEntity player, Zone zone)
    {
        try
        {
            await services.GetRequiredService<BuffRegistry>().OnPlayerEnteredAsync(player, zone);
        }
        catch (Exception exception)
        {
            log.LogWarning(exception, "world: buffs of {Name} failed", player.Name);
        }
    }

    /// <summary>Daily/weekly resets: catch the character up and keep the reset clock running.</summary>
    private void StartResetClock(PlayerEntity player)
    {
        try
        {
            services.GetRequiredService<ResetClockRegistry>().OnPlayerEntered(player);
        }
        catch (Exception exception)
        {
            log.LogWarning(exception, "world: reset clock for {Name} failed", player.Name);
        }
    }

    /// <summary>The other members of the player's party see the stage it is now on.</summary>
    private async Task NotifyPartyAsync(PlayerEntity player)
    {
        try
        {
            await services.GetRequiredService<PartyMemberNotifyRegistry>().InfoAsync(player);
        }
        catch (Exception exception)
        {
            log.LogWarning(exception, "world: party update for {Name} failed", player.Name);
        }
    }

    /// <summary>Remove a player from the world and tell the players that saw it that it is gone.</summary>
    public Task LeaveAsync(PlayerEntity player, uint reason) => LeaveAsync(player, reason, zoneChange: false);

    /// <summary>
    /// Remove a player entity from its zone; on a <paramref name="zoneChange"/> its successor already stands in its place.
    /// </summary>
    private async Task LeaveAsync(PlayerEntity player, uint reason, bool zoneChange)
    {
        var mapped = new KeyValuePair<long, PlayerEntity>(player.CharacterId, player);
        if (!zoneChange && !_byCharacter.TryRemove(mapped))
        {
            return;
        }

        player.Session.Closed -= OnSessionClosed;
        services.GetRequiredService<ZoneLootRegistry>().Forget(player.CharacterId);

        await services.GetRequiredService<PlayerLeaveRegistry>().SaveAsync(player, zoneChange);

        if (!_zones.TryGetValue(player.ZoneUid, out var zone))
        {
            return;
        }

        var playerKey = AoiKey.Of(player);
        var watchers = AoiVisibility.Watchers(zone, playerKey);
        zone.Players.TryRemove(player.CharacterId, out _);

        lock (zone.Aoi)
        {
            foreach (var watcher in watchers)
            {
                zone.Aoi.FindView(watcher.CharacterId)?.Known.Remove(playerKey);
            }

            zone.Aoi.DropView(player.CharacterId);
        }

        var disappear = player.DisappearPacket(reason).Msg;
        foreach (var watcher in watchers)
        {
            await Send(watcher, PacketType.GameClientDisappearEntity, disappear);
        }

        log.LogInformation("world: {Name} left zone {Zone}", player.Name, player.ZoneUid);
    }

    /// <summary>Movement: update the player's state, re-evaluate its view on a sector change and broadcast to observers.</summary>
    public async Task MoveAsync(PlayerEntity player, _packet_c_syncUser syncPacket)
    {
        var zone = ZoneOf(player);
        var cellBefore = zone?.Aoi.CellOf(player.Position);

        player.Position = syncPacket.Loc ?? player.Position;
        player.Direction = syncPacket.Direction ?? player.Direction;
        player.Destination = syncPacket.DestLoc ?? player.Destination;
        player.MoveSpeed = syncPacket.MoveSpeed;
        player.State = syncPacket.State;
        player.AnimState = syncPacket.AnimState;
        player.HeightState = syncPacket.HeightState;

        if (zone is not null && zone.Aoi.CellOf(player.Position) != cellBefore)
        {
            await AoiVisibility.RefreshPlayerAsync(zone, player);
        }

        var sync = player.ToSync();
        foreach (var observer in Observers(player))
        {
            await Send(observer, PacketType.GameClientSyncUser, sync);
        }
    }

    public async Task SyncStateAsync(PlayerEntity player, int state, int animState)
    {
        player.State = state;
        player.AnimState = animState;

        var message = new GAME_CLIENT_SYNC_STATE
        {
            UserUid = player.CharacterId,
            State = state,
            AnimState = animState,
            Loc = player.Position,
            Direction = player.Direction,
        };

        foreach (var observer in Observers(player))
        {
            await Send(observer, PacketType.GameClientSyncState, message);
        }
    }

    /// <summary>
    /// Re-spawn everything in view for <paramref name="player"/> (CLIENT_GAME_SPAWN): forget what its client was shown and send
    /// APPEAR for every entity in its view again. Players that already see it are untouched.
    /// </summary>
    public async Task RespawnViewAsync(PlayerEntity player)
    {
        if (ZoneOf(player) is not { } zone)
        {
            return;
        }

        lock (zone.Aoi)
        {
            zone.Aoi.ViewOf(player.CharacterId).Known.Clear();
        }

        await AoiVisibility.RefreshPlayerAsync(zone, player);
    }

    /// <summary>Who can see <paramref name="player"/>: the players of its zone that have it spawned (AOI, 3x3 sectors).</summary>
    public IEnumerable<PlayerEntity> Observers(PlayerEntity player) =>
        ZoneOf(player) is { } zone ? AoiVisibility.Watchers(zone, AoiKey.Of(player)) : [];

    /// <summary>What <paramref name="player"/> has spawned right now (0 = every entity type; 2 = monsters...).</summary>
    public IReadOnlyList<IWorldEntity> Visible(PlayerEntity player, int entityType = 0) =>
        ZoneOf(player) is { } zone ? AoiVisibility.KnownBy(zone, player, entityType) : [];

    private float CellSizeOf(int stageId)
    {
        try
        {
            var stage = services.GetRequiredService<GameTables>().Table("STAGE").Find("StageID", stageId);

            return stage?.Int("BlockSize") ?? 0;
        }
        catch (Exception exception)
        {
            log.LogDebug(exception, "world: no BlockSize for stage {Stage}", stageId);

            return 0;
        }
    }

    /// <summary>Session.Closed is an event, so this must be async void: every exception is caught here, otherwise one
    /// failed leave would take the whole server process down.</summary>
    private async void OnSessionClosed(Session session)
    {
        try
        {
            await LeaveAllAsync(session);
        }
        catch (Exception exception)
        {
            log.LogError(exception, "world: cleanup after disconnect of session {Session} failed", session.Id);
        }
    }

    private async Task LeaveAllAsync(Session session)
    {
        var players = _byCharacter.Values.Where(p => p.Session == session).ToList();

        foreach (var player in players)
        {
            try
            {
                await LeaveAsync(player, reason: 0);
            }
            catch (Exception exception)
            {
                log.LogError(exception, "world: leave of {Name} after disconnect failed", player.Name);
            }
        }
    }

    private async Task Send(PlayerEntity to, PacketType id, IMessage message)
    {
        try
        {
            await to.Session.SendAsync((ushort)id, message.ToByteArray());
        }
        catch (Exception exception)
        {
            log.LogDebug(exception, "world: send to {Name} failed", to.Name);
        }
    }
}
