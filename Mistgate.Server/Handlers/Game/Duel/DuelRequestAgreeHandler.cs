using Mistgate.Game.Duel;
using Mistgate.Game.Guilds.Coop;
using Mistgate.Game.PlayerKill;
using Mistgate.Game.World;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Duel;

/// <summary>
/// CLIENT_GAME_DUEL_REQUEST_AGREE {request_uid, agree} -> GAME_CLIENT_DUEL_REQUEST_AGREE to both sides; on agreement
/// both receive GAME_CLIENT_DUEL_START (flag uid, opponent uid, end time in ms) and the Duel PK mode; blows count after
/// the start countdown, inside the ring around the flag (DuelService). The duel counts for both sides' guild missions.
/// Neither side may still be on its duel cooldown, stand in a safe area or already be in a duel (then both sides are
/// told: the request is used up).
/// </summary>
[Packet(PacketType.ClientGameDuelRequestAgree)]
public sealed class DuelRequestAgreeHandler(
    DuelRegistry duels,
    DuelService duelService,
    WorldService world,
    PkStateService pkStates,
    GuildCoopProgressService guildMissions,
    SafeAreaRegistry safeAreas)
    : PacketHandler<CLIENT_GAME_DUEL_REQUEST_AGREE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_DUEL_REQUEST_AGREE req)
    {
        var reply = new GAME_CLIENT_DUEL_REQUEST_AGREE { Agree = req.Agree };

        if (ctx.Session.CharacterId is not { } characterId)
        {
            reply.Result = (int)PacketError.CommonNotExistsCharacter;
        }
        else if (!duels.TakeRequest(req.RequestUid, characterId))
        {
            reply.Result = (int)PacketError.DuelAgreeTimeOver;
        }
        else if (req.Agree && DuelConflict(characterId, req.RequestUid) is { } conflict)
        {
            await RefuseAsync(ctx, reply, req.RequestUid, conflict);
            return;
        }
        else if (req.Agree && duelService.OnCooldown(characterId))
        {
            reply.Result = (int)PacketError.DuelCannotRequestDuelRecentlyUser;
        }
        else if (req.Agree && duelService.OnCooldown(req.RequestUid))
        {
            reply.Result = (int)PacketError.DuelCannotRequestDuelRecentlyTarget;
        }
        else if (!req.Agree)
        {
            var denial = new GAME_CLIENT_DUEL_REQUEST_AGREE { Result = (int)PacketError.DuelDeny, Agree = false };
            await world.SendToAsync(req.RequestUid, PacketType.GameClientDuelRequestAgree, denial);
        }
        else if (world.Find(req.RequestUid) is not { } requester
                 || world.Find(characterId) is not { } self
                 || requester.ZoneUid != self.ZoneUid)
        {
            reply.Result = (int)PacketError.DuelNotExistTarget;
        }
        else if (InSafeArea(requester) || InSafeArea(self))
        {
            reply.Result = (int)PacketError.DuelSafeStage;
        }
        else
        {
            await StartDuelAsync(ctx, reply, requester, self);
            return;
        }

        await ctx.SendAsync(PacketType.GameClientDuelRequestAgree, reply);
    }

    private bool InSafeArea(PlayerEntity player) =>
        world.FindZone(player.ZoneUid) is { } zone && safeAreas.Holds(zone.StageId, player);

    private async Task StartDuelAsync(
        PacketContext ctx,
        GAME_CLIENT_DUEL_REQUEST_AGREE reply,
        PlayerEntity requester,
        PlayerEntity self)
    {
        if (await duelService.StartAsync(requester, self) is not { } started)
        {
            var conflict = DuelConflict(self.CharacterId, requester.CharacterId)
                           ?? ((int)PacketError.DuelAlreadyDuelState, (int)PacketError.DuelAlreadyDuelState);
            await RefuseAsync(ctx, reply, requester.CharacterId, conflict);
            return;
        }

        var (flag, ends) = started;

        await world.SendToAsync(
            requester.CharacterId,
            PacketType.GameClientDuelRequestAgree,
            new GAME_CLIENT_DUEL_REQUEST_AGREE { Agree = true });
        await world.SendToAsync(requester.CharacterId, PacketType.GameClientDuelStart, new GAME_CLIENT_DUEL_START
        {
            FlagObjUid = flag,
            TargetUid = self.CharacterId,
            DuelMsTime = ends,
        });

        await ctx.SendAsync(PacketType.GameClientDuelRequestAgree, reply);
        await ctx.SendAsync(PacketType.GameClientDuelStart, new GAME_CLIENT_DUEL_START
        {
            FlagObjUid = flag,
            TargetUid = requester.CharacterId,
            DuelMsTime = ends,
        });

        await guildMissions.OnContentUsedAsync(requester.CharacterId, CoopContents.Duel);
        await guildMissions.OnContentUsedAsync(self.CharacterId, CoopContents.Duel);

        // both fight in the Duel PK mode until the duel ends
        await pkStates.RefreshModeAsync(requester);
        await pkStates.RefreshModeAsync(self);
    }

    /// <summary>The errors of the agreeing side and of the requester when either already duels (null when neither does).</summary>
    private (int Self, int Requester)? DuelConflict(long selfId, long requesterId)
    {
        if (duels.InDuel(selfId))
        {
            return ((int)PacketError.DuelAlreadyDuelState, (int)PacketError.DuelTargetAlreadyDuelState);
        }

        if (duels.InDuel(requesterId))
        {
            return ((int)PacketError.DuelTargetAlreadyDuelState, (int)PacketError.DuelAlreadyDuelState);
        }

        return null;
    }

    /// <summary>A refused agreement: the agreeing side and the requester (whose request is used up) each get their error.</summary>
    private async Task RefuseAsync(
        PacketContext ctx,
        GAME_CLIENT_DUEL_REQUEST_AGREE reply,
        long requesterId,
        (int Self, int Requester) errors)
    {
        reply.Result = errors.Self;
        await ctx.SendAsync(PacketType.GameClientDuelRequestAgree, reply);

        var refusal = new GAME_CLIENT_DUEL_REQUEST_AGREE { Result = errors.Requester, Agree = false };
        await world.SendToAsync(requesterId, PacketType.GameClientDuelRequestAgree, refusal);
    }
}
