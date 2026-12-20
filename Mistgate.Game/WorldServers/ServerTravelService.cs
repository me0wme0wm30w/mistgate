using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Mistgate.Game.Auth;
using Mistgate.Game.Characters;
using Mistgate.Game.Warp;
using Mistgate.Game.World;
using Mistgate.Net.Handling;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.WorldServers;

/// <summary>
/// Temporary world travel, arrival and return (the departures: <see cref="ExpeditionService"/>, <see cref="ConquerServerService"/>).
/// Official flow:
/// <list type="number">
/// <item>CLIENT_GAME_SERVER_EXPEDITION_START / CONQUER_SERVER_START -> reply with the target Gateway ip/port. The client
/// disconnects and connects there.</item>
/// <item>CLIENT_GAME_TRANS_SERVER_AUTH on the new socket (<see cref="TransServerType"/> 1 / 3) -> GAME_CLIENT_AUTH ->
/// CLIENT_GAME_TRANS_SERVER_SELECT_CHARACTER -> WORLD_CLIENT_SELECT_CHARACTER -> NOTIFY_WARP_READY -> WARP_START at the arrival
/// point (Server_Visit_Arrival_Warp_locationID / Conquer_Server_Arrival_Warp_locationID).</item>
/// <item>Return (CLIENT_WORLD_REQUEST_TRANS_SERVER_RETURN, window/round end, last life lost) ->
/// WORLD_CLIENT_SERVER_EXPEDITION_RETURN_WORLD {origin ip/port/world} -> reconnect (<see cref="TransServerType"/> 2) ->
/// CLIENT_GAME_TRANS_SERVER_RETURN_AUTH -> CLIENT_GAME_TRANS_SERVER_RETURN_SELECT_CHARACTER -> the character is back where it
/// left its home world.</item>
/// </list>
/// On a single node the "other server" is the same Gateway and the session's world switches on the reconnect; in a cluster the
/// reply names the Gateway of the node hosting the target world, which picks up the transit and the visit from the cluster store.
/// </summary>
public sealed class ServerTravelService(
    GameDbContext db,
    WorldRegistry worlds,
    WorldService world,
    CharacterService characters,
    WarpService warps,
    AuthTickets tickets,
    PresenceService presence,
    ILogger<ServerTravelService> log)
{
    /// <summary>WORLD_CLIENT_SERVER_EXPEDITION_RETURN_WORLD.result_type: why the character goes home.</summary>
    public const int ReturnReasonRequest = 0, ReturnReasonTimeOver = 1, ReturnReasonNoLife = 2;

    /// <summary>
    /// CLIENT_GAME_TRANS_SERVER_SELECT_CHARACTER (arrival on the visited world) / _RETURN_SELECT_CHARACTER (back home):
    /// bind the session to the character and its world, answer WORLD_CLIENT_SELECT_CHARACTER (the client continues with
    /// NOTIFY_WARP_READY like a normal character select). Without a pending transit the character simply logs in at home.
    /// </summary>
    public async Task<bool> SelectAsync(PacketContext ctx, long characterUid, bool isReturn)
    {
        var character = await characters.FindAsync(characterUid);
        if (character is null || character.AccountId != ctx.Session.AccountId)
        {
            ctx.Log.LogWarning("trans-server select of foreign/unknown character {Id}", characterUid);
            return false;
        }

        var transit = await worlds.TakeTransitAsync(character.AccountId);
        var visit = await worlds.AdoptVisitAsync(character.Id);

        var arriving = !isReturn
            && visit is not null
            && transit is { Type: TransServerType.Expedition or TransServerType.Conquer }
            && transit.CharacterId == character.Id;

        if (arriving)
        {
            worlds.BindSession(visit!, ctx.Session);
            ctx.Session.WorldId = visit!.TargetWorldId;
        }
        else
        {
            ctx.Session.WorldId = visit?.TargetWorldId ?? character.WorldId;
        }

        ctx.Session.CharacterId = character.Id;
        await characters.TouchLoginAsync(character);

        log.LogInformation(
            "trans-server: {Name} {Kind} on world {World} (transit {Transit})",
            character.Name,
            isReturn ? "returned" : "arrived",
            ctx.Session.WorldId,
            transit?.Type);

        var worldId = ctx.Session.WorldId ?? character.WorldId;
        await ctx.SendAsync(new WORLD_CLIENT_SELECT_CHARACTER
        {
            GameserverIp = worlds.HostOf(worldId),
            GameserverPort = worlds.PortOf(worldId),
            UidUm = (ulong)character.Id,
            AuthKey = await tickets.IssueAsync(character.AccountId, character.Id, worldId),
        });

        return true;
    }

    /// <summary>Put the character back where it left home and end the visit. Returns the RETURN_WORLD message (null = no visit).</summary>
    private async Task<WORLD_CLIENT_SERVER_EXPEDITION_RETURN_WORLD?> SendHomeAsync(WorldVisit visit, int reason, bool reconnect)
    {
        if (await worlds.EndVisitAsync(visit.CharacterId) is null)
        {
            return null;
        }

        var character = await db.Characters.FirstOrDefaultAsync(row => row.Id == visit.CharacterId);
        if (character is null)
        {
            return null;
        }

        if (visit.ReturnStageId > 0 && warps.StageExists(visit.ReturnStageId))
        {
            character.Location.StageId = visit.ReturnStageId;
            (character.Location.X, character.Location.Y, character.Location.Z) = (visit.ReturnX, visit.ReturnY, visit.ReturnZ);
        }

        await db.SaveChangesAsync();

        if (reconnect)
        {
            var transit = new WorldTransit(character.AccountId, character.Id, TransServerType.Return, character.WorldId, UnixTime.Now);
            await worlds.IssueTransitAsync(transit);
        }

        log.LogInformation(
            "trans-server: {Name} returns home to world {World} (reason {Reason})",
            character.Name,
            character.WorldId,
            reason);

        return new WORLD_CLIENT_SERVER_EXPEDITION_RETURN_WORLD
        {
            Result = true,
            OriginIp = worlds.HostOf(character.WorldId),
            OriginPort = worlds.PortOf(character.WorldId),
            OriginWorldid = character.WorldId,
            ResultType = reason,
            Level = character.Level,
            Exp = (ulong)Math.Max(0, character.Exp),
        };
    }

    /// <summary>CLIENT_WORLD_REQUEST_TRANS_SERVER_RETURN: the session's character leaves the visited world.</summary>
    public async Task<WORLD_CLIENT_SERVER_EXPEDITION_RETURN_WORLD> RequestReturnAsync(PacketContext ctx)
    {
        if (ctx.Session.CharacterId is not { } characterId || worlds.VisitOf(characterId) is not { } visit)
        {
            return new WORLD_CLIENT_SERVER_EXPEDITION_RETURN_WORLD { Result = false, ResultType = ReturnReasonRequest };
        }

        if (world.Find(characterId) is { } player)
        {
            await world.LeaveAsync(player, reason: 0);
        }

        var reply = await SendHomeAsync(visit, ReturnReasonRequest, reconnect: true)
            ?? new WORLD_CLIENT_SERVER_EXPEDITION_RETURN_WORLD();
        ctx.Session.WorldId = visit.HomeWorldId;

        return reply;
    }

    /// <summary>Window / round over or no lives left: send the visitor home (pushes RETURN_WORLD to its session).</summary>
    public async Task ForceReturnAsync(WorldVisit visit, int reason)
    {
        var player = world.Find(visit.CharacterId);

        var reply = await SendHomeAsync(visit, reason, reconnect: true);
        if (reply is null || player is null)
        {
            return;
        }

        await world.LeaveAsync(player, reason: 0);
        player.Session.WorldId = visit.HomeWorldId;
        await presence.SendAsync(player, PacketType.WorldClientServerExpeditionReturnWorld, reply);
    }

    /// <summary>The visitor's connection closed: it is home again on its next login (no reconnect transit).</summary>
    public async Task AbandonAsync(WorldVisit visit) =>
        await SendHomeAsync(visit, ReturnReasonRequest, reconnect: false);

    /// <summary>An expedition visitor died: one life less; the last one sends it home (GAME_CLIENT_SERVER_EXPEDITION_LIFE_UPDATE).</summary>
    public async Task OnDeathAsync(long characterId)
    {
        if (worlds.VisitOf(characterId) is not { Kind: TransServerType.Expedition } visit)
        {
            return;
        }

        if (world.Find(characterId) is not { } player)
        {
            return;
        }

        visit.LifeCount = Math.Max(0, visit.LifeCount - 1);

        var lifeUpdate = new GAME_CLIENT_SERVER_EXPEDITION_LIFE_UPDATE { LifeCount = visit.LifeCount };
        await presence.SendAsync(player, PacketType.GameClientServerExpeditionLifeUpdate, lifeUpdate);

        if (visit.LifeCount == 0)
        {
            await ForceReturnAsync(visit, ReturnReasonNoLife);
        }
    }
}
