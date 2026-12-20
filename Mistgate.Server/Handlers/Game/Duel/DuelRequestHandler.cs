using Mistgate.Game.Combat;
using Mistgate.Game.Duel;
using Mistgate.Game.PlayerKill;
using Mistgate.Game.World;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Duel;

/// <summary>
/// CLIENT_GAME_DUEL_REQUEST {target_uid} -> GAME_CLIENT_DUEL_REQUEST; the target (same zone, within
/// SYSTEM_DATA.ShowdownRequstDistance metres, not dueling) receives
/// GAME_CLIENT_DUEL_REQUEST_INFO and answers with CLIENT_GAME_DUEL_REQUEST_AGREE within 30 s. A side that dueled a moment
/// ago (duel cooldown buff) cannot be part of a new request, nor can a side standing in a safe area.
/// </summary>
[Packet(PacketType.ClientGameDuelRequest)]
public sealed class DuelRequestHandler(
    DuelRegistry duels,
    DuelService duelService,
    DuelRulesRegistry rules,
    WorldService world,
    SafeAreaRegistry safeAreas)
    : PacketHandler<CLIENT_GAME_DUEL_REQUEST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_DUEL_REQUEST req)
    {
        var reply = new GAME_CLIENT_DUEL_REQUEST { TargetUid = req.TargetUid };
        var challenger = ctx.Session.CharacterId is { } characterId ? world.Find(characterId) : null;
        var target = world.Find(req.TargetUid);

        if (challenger is null)
        {
            reply.Result = (int)PacketError.CommonNotExistsCharacter;
        }
        else if (target is null || target.CharacterId == challenger.CharacterId || target.ZoneUid != challenger.ZoneUid)
        {
            reply.Result = (int)PacketError.DuelNotExistTarget;
        }
        else if (rules.RequestDistance > 0 && PlanarMath.Dist(challenger.Position, target.Position) > rules.RequestDistance)
        {
            reply.Result = (int)PacketError.DuelTargetIsFar;
        }
        else if (InSafeArea(challenger) || InSafeArea(target))
        {
            reply.Result = (int)PacketError.DuelSafeStage;
        }
        else if (duels.InDuel(challenger.CharacterId))
        {
            reply.Result = (int)PacketError.DuelAlreadyDuelState;
        }
        else if (duels.InDuel(target.CharacterId))
        {
            reply.Result = (int)PacketError.DuelTargetAlreadyDuelState;
        }
        else if (duelService.OnCooldown(challenger.CharacterId))
        {
            reply.Result = (int)PacketError.DuelCannotRequestDuelRecentlyUser;
        }
        else if (duelService.OnCooldown(target.CharacterId))
        {
            reply.Result = (int)PacketError.DuelCannotRequestDuelRecentlyTarget;
        }
        else if (duels.HasPendingRequest(challenger.CharacterId))
        {
            reply.Result = (int)PacketError.DuelAlreadyDuelRequestState;
        }
        else
        {
            duels.Request(challenger.CharacterId, target.CharacterId);

            var requestInfo = new GAME_CLIENT_DUEL_REQUEST_INFO
            {
                RequestUid = challenger.CharacterId,
                RequestMsTime = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            };
            await world.SendToAsync(target.CharacterId, PacketType.GameClientDuelRequestInfo, requestInfo);
        }

        await ctx.SendAsync(PacketType.GameClientDuelRequest, reply);
    }

    private bool InSafeArea(PlayerEntity player) =>
        world.FindZone(player.ZoneUid) is { } zone && safeAreas.Holds(zone.StageId, player);
}
