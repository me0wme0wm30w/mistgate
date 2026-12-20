using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Mistgate.Config;
using Mistgate.Domain.Characters;
using Mistgate.Game.Characters;
using Mistgate.Game.GuildWars.Battlefields;
using Mistgate.Game.Items;
using Mistgate.Game.Stats;
using Mistgate.Game.World;
using Mistgate.Game.WorldServers;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Game.Warp;

/// <summary>
/// Moves a character between stages/positions. The flow mirrors the initial world entry:
///   server: GAME_CLIENT_WARP_READY (target stage + position) -> client: CLIENT_GAME_NOTIFY_WARP_READY ->
///   server: GAME_CLIENT_WARP_START -> client loads -> CLIENT_GAME_END_LOADING -> player (re)enters its WorldService zone.
/// The new location is persisted before WARP_READY so WARP_START / END_LOADING pick it up. A cross-stage warp removes
/// the player from its zone right away (others get DISAPPEAR); a same-stage warp moves it in place.
/// </summary>
public sealed class WarpService(WorldService world, CharacterService characters, ProfileService profiles, GameTables data,
    ServerConfig config, ExpBoosterRegistry booster, WorldRegistry worlds, LiveVitalsRegistry liveVitals)
{
    private const int DefaultEscapeCooldownSeconds = 600;

    public bool StageExists(int stageId) => data.Stages.ContainsKey(stageId);

    /// <summary>WARP_LOCATION row by WarpId.</summary>
    public WarpTarget? Location(int warpId)
    {
        if (warpId <= 0 || data.Table("WARP_LOCATION").Find("WarpId", warpId) is not { } row)
        {
            return null;
        }

        var position = ParseXyz(row["Coordinate"]);

        return new WarpTarget(row.Int("Arrival_StageId"), position[0], position[1], position[2], row.Float("RotationYaw"), warpId);
    }

    /// <summary>PORTAL row (by portal trigger id or name) -> its WARP_LOCATION.</summary>
    public WarpTarget? Portal(int portalId)
    {
        var portals = data.Table("PORTAL");
        var portal = portals.Find("PortalTriggerId", portalId) ?? portals.Find("Name", portalId);
        if (portal is null)
        {
            return null;
        }

        if (Location(portal.Int("WarpId")) is { } target)
        {
            return target;
        }

        var arrivalStage = portal.Int("ArrivalStageId");

        return arrivalStage > 0 ? StartOf(arrivalStage) : null;
    }

    /// <summary>Safe spot for a stage: its revival safety warp, then its return warp, then the class start point.</summary>
    public WarpTarget Escape(int stageId, int classId)
    {
        var stage = data.Table("STAGE").Find("StageID", stageId);
        if (stage is not null)
        {
            var revival = data.Table("REVIVAL").Find("RevivalId", stage.Int("RevivalId"));
            if (revival is not null && Location(revival.Int("SafetyWarpId01")) is { } safety)
            {
                return safety;
            }

            if (Location(stage.Int("ReturnWarpLocation")) is { } returnWarp)
            {
                return returnWarp;
            }

            if (Location(stage.Int("RestartWarpLocation")) is { } restart)
            {
                return restart;
            }
        }

        var start = data.StartFor(classId);

        return new WarpTarget(
            start.InitStageId,
            start.InitPosition.ElementAtOrDefault(0),
            start.InitPosition.ElementAtOrDefault(1),
            start.InitPosition.ElementAtOrDefault(2));
    }

    /// <summary>Where leaving an instance stage goes: STAGE.ReturnWarpLocation, else the escape spot.</summary>
    public WarpTarget Return(int stageId, int classId)
    {
        var returnWarpId = data.Table("STAGE").Find("StageID", stageId)?.Int("ReturnWarpLocation") ?? 0;
        var target = Location(returnWarpId) ?? Escape(stageId, classId);

        return target with { PreferEscape = true };
    }

    /// <summary>Cooldown of the escape / emergency warp (SYSTEM_DATA.CommonSafetyResetTime).</summary>
    public int EscapeCooldownSeconds
    {
        get
        {
            var seconds = data.Table("SYSTEM_DATA").Rows.FirstOrDefault()?.Int("CommonSafetyResetTime") ?? 0;
            return seconds > 0 ? seconds : DefaultEscapeCooldownSeconds;
        }
    }

    public bool IsInstance(int stageId) => data.Stages.TryGetValue(stageId, out var stage) && !StageKinds.IsOpenWorld(stage.StageType);

    /// <summary>The saved escape position, or null when none / its stage is gone.</summary>
    public async Task<WarpTarget?> EscapePositionAsync(long characterId)
    {
        var profile = await profiles.GetAsync(characterId);
        if (profile.EscapeStageId <= 0 || !StageExists(profile.EscapeStageId))
        {
            return null;
        }

        if (profile is { EscapeX: 0, EscapeY: 0, EscapeZ: 0 })
        {
            return null;
        }

        return new WarpTarget(profile.EscapeStageId, profile.EscapeX, profile.EscapeY, profile.EscapeZ);
    }

    /// <summary>Seconds left on the escape cooldown (0 = ready).</summary>
    public async Task<long> EscapeCooldownLeftAsync(long characterId)
    {
        var profile = await profiles.GetAsync(characterId);
        var readyAt = profile.EscapeWarpAt + EscapeCooldownSeconds;

        return Math.Max(0, readyAt - DateTimeOffset.UtcNow.ToUnixTimeSeconds());
    }

    /// <summary>Start the escape cooldown (call after a successful escape / emergency warp; saved with the warp).</summary>
    public async Task MarkEscapeUsedAsync(long characterId)
    {
        var profile = await profiles.GetAsync(characterId);
        profile.EscapeWarpAt = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    }

    /// <summary>Some WARP_LOCATION arriving at the stage (used when only a stage id is known).</summary>
    public WarpTarget? StartOf(int stageId)
    {
        var row = data.Table("WARP_LOCATION").Where("Arrival_StageId", stageId).FirstOrDefault();
        if (row is null)
        {
            return null;
        }

        var position = ParseXyz(row["Coordinate"]);

        return new WarpTarget(stageId, position[0], position[1], position[2], row.Float("RotationYaw"), row.Int("WarpId"));
    }

    /// <summary>
    /// Map waypoint at a teleport destination: the WAYPOINT_&lt;stage&gt; row (the _Global variant first) whose WarpCoordinate or
    /// Location lies within <paramref name="radius"/> (2D) of the target. Null = free position, no waypoint.
    /// </summary>
    public CsvRow? WaypointAt(int stageId, float x, float y, float radius = 400) => WaypointFinder.Closest(data, stageId, x, y, radius);

    /// <summary>
    /// Pay for a waypoint teleport: WaypointWarpNeedItemId/Count (teleport scroll, matched by item id or UseId) when owned,
    /// otherwise WaypointWarpNeedCostId/Count. Returns ItemOpsService.Ok or PacketError.WarpNotEnoughCost.
    /// </summary>
    public async Task<int> ChargeWaypointAsync(
        long characterId,
        CsvRow waypoint,
        ItemOpsService itemOps,
        ItemChanges changes)
    {
        var itemId = waypoint.Int("WaypointWarpNeedItemId");
        var itemCount = waypoint.Long("WaypointWarpNeedItemCount");
        var costType = waypoint.Int("WaypointWarpNeedCostId");
        var costAmount = waypoint.Long("WaypointWarpNeedCostCount");

        var needsItem = itemId > 0 && itemCount > 0;
        var needsCost = costType > 0 && costAmount > 0;
        if (!needsItem && !needsCost)
        {
            return ItemOpsService.Ok;
        }

        if (needsItem && await itemOps.ChargeAsync(characterId, changes, [(itemId, itemCount)]) == ItemOpsService.Ok)
        {
            return ItemOpsService.Ok;
        }

        if (needsCost
            && await itemOps.ChargeAsync(characterId, changes, costs: [(costType, costAmount)]) == ItemOpsService.Ok)
        {
            return ItemOpsService.Ok;
        }

        return (int)PacketError.WarpNotEnoughCost;
    }

    /// <summary>Warp the session's character. Returns a PacketError code (0 = WARP_READY sent).</summary>
    public async Task<int> WarpAsync(PacketContext ctx, WarpTarget requested, uint method = 0, uint warpArg = 0)
    {
        if (ctx.Session.CharacterId is not { } characterId || await characters.FindAsync(characterId) is not { } character)
        {
            return (int)PacketError.CommonNotExistsCharacter;
        }

        if (!StageExists(requested.StageId))
        {
            return (int)PacketError.WarpArrivalStageEmpty;
        }

        // A plain, portal or waiting-zone warp onto a guild war battlefield goes through the war (camp spot, instance zone).
        if (requested.ZoneUid == 0 && IsGuildWarStage(requested.StageId))
        {
            return await ctx.Services.GetRequiredService<GuildWarEntryService>().EnterStageAsync(
                ctx,
                requested.StageId);
        }

        var target = await ResolveTargetAsync(characterId, character, requested);
        if (target is null)
        {
            return (int)PacketError.WarpWrongLocationId;
        }

        var (destination, sameStage) = target.Value;
        var player = world.Find(characterId);

        if (!sameStage)
        {
            await TrackEscapeAsync(
                characterId,
                character.Location.StageId,
                player?.Position.X ?? character.Location.X,
                player?.Position.Y ?? character.Location.Y,
                player?.Position.Z ?? character.Location.Z,
                destination);
        }

        await characters.SaveLocationAsync(characterId, destination.X, destination.Y, destination.Z, destination.StageId);

        var location = new _vector3 { X = destination.X, Y = destination.Y, Z = destination.Z };
        if (player is not null)
        {
            await LeaveOrMoveAsync(player, location, sameStage);
        }

        await SendWarpReadyAsync(ctx, character, destination, location, sameStage, method, warpArg);
        await profiles.SaveAsync();

        LogWarp(ctx, character, destination, sameStage);

        return 0;
    }

    /// <summary>"(X=1,Y=2,Z=3)" -> [1,2,3]</summary>
    public static float[] ParseXyz(string text) => WaypointFinder.ParseXyz(text);

    private static void LogWarp(PacketContext ctx, Character character, WarpTarget destination, bool sameStage)
    {
        ctx.Log.LogInformation(
            "warp: {Name} -> stage {Stage} ({X},{Y},{Z}) loc {Loc} same={Same}",
            character.Name,
            destination.StageId,
            destination.X,
            destination.Y,
            destination.Z,
            destination.LocationId,
            sameStage);
    }

    private bool IsGuildWarStage(int stageId)
    {
        return data.Stages.TryGetValue(stageId, out var stage) && stage.StageType is "21" or "22" or "23" or "31" or "40";
    }

    /// <summary>
    /// The final destination and whether it stays on the current stage; null when no usable position exists. Another
    /// instance of the same stage counts as a new zone.
    /// </summary>
    private async Task<(WarpTarget Target, bool SameStage)?> ResolveTargetAsync(long characterId, Character character, WarpTarget target)
    {
        var currentStage = character.Location.StageId;
        if (target.PreferEscape && IsInstance(currentStage)
            && await EscapePositionAsync(characterId) is { } escape && escape.StageId != currentStage)
        {
            target = escape;
        }

        var sameStage = currentStage == target.StageId
            && (target.ZoneUid == 0 || world.Find(characterId)?.ZoneUid == target.ZoneUid);

        // Never hand the client a (0,0,0) position: it snaps the player there.
        if (target is { X: 0, Y: 0, Z: 0 })
        {
            if (sameStage)
            {
                target = target with { X = character.Location.X, Y = character.Location.Y, Z = character.Location.Z };
            }
            else if (StartOf(target.StageId) is { } start && start is not { X: 0, Y: 0, Z: 0 })
            {
                target = start;
            }
            else
            {
                return null;
            }
        }

        return (target, sameStage);
    }

    private async Task LeaveOrMoveAsync(PlayerEntity player, _vector3 location, bool sameStage)
    {
        if (!sameStage)
        {
            await world.LeaveAsync(player, reason: 0);
            return;
        }

        var sync = new _packet_c_syncUser
        {
            Loc = location,
            DestLoc = location,
            Direction = player.Direction,
            State = player.State,
        };
        await world.MoveAsync(player, sync);
    }

    private async Task SendWarpReadyAsync(PacketContext ctx, Character character, WarpTarget destination, _vector3 location,
        bool sameStage, uint method, uint warpArg)
    {
        liveVitals.CopyTo(character);
        var profile = await profiles.GetAsync(character.Id);
        var zoneUid = destination.ZoneUid > 0
            ? destination.ZoneUid
            : worlds.ZoneUid(worlds.PlayWorldOf(character.Id, character.WorldId), destination.StageId);

        await ctx.SendAsync(PacketType.GameClientWarpReady, new GAME_CLIENT_WARP_READY
        {
            GameserverIp = config.PublicHost,
            GameserverPort = config.GatewayPort,
            ZoneUnique = (ulong)zoneUid,
            StageId = (uint)destination.StageId,
            Loc = location,
            WarpArg = warpArg,
            WarpLocationId = (uint)Math.Max(0, destination.LocationId),
            WarpMethod = method,
            WarpRotation = destination.Yaw,
            IsSameStageWarp = sameStage,
            CharInfo = new _characterInfo
            {
                StageID = destination.StageId,
                Loc = location,
                ClassId = (uint)character.ClassId,
                WorldId = (uint)character.WorldId,
                Exp = character.Exp,
                CurrentHp = (uint)character.Vitals.Hp,
                CurrentMana = (uint)character.Vitals.Mana,
                CurrentVigor = (uint)character.Vitals.Vigor,
                CurrentRage = (uint)character.Vitals.Rage,
                PkPoint = profile.AlignmentPoints,
                Profile = profile.Profile,
                ExpBoosterLeftTime = (uint)Math.Max(0, await booster.LeftAsync(character.Id)),
            },
        });
    }

    /// <summary>Cross-stage bookkeeping: field -> instance saves where the player stood; arriving in a field records the arrival.</summary>
    private async Task TrackEscapeAsync(long characterId, int fromStage, float x, float y, float z, WarpTarget to)
    {
        var profile = await profiles.GetAsync(characterId);

        if (!IsInstance(to.StageId))
        {
            (profile.EscapeStageId, profile.EscapeX, profile.EscapeY, profile.EscapeZ) = (to.StageId, to.X, to.Y, to.Z);
            return;
        }

        if (!IsInstance(fromStage) && StageExists(fromStage))
        {
            (profile.EscapeStageId, profile.EscapeX, profile.EscapeY, profile.EscapeZ) = (fromStage, x, y, z);
        }
    }
}
