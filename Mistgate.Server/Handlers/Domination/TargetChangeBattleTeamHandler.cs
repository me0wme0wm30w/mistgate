using Mistgate.Game.Characters;
using Mistgate.Game.Party;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Domination;

/// <summary>
/// CLIENT_SERVER_TARGET_CHANGE_BATTLE_TEAM -> SERVER_CLIENT_TARGET_CHANGE_BATTLE_TEAM (+ _NOTIFY to the party): the
/// leader swaps two slots.
/// </summary>
[Packet(PacketType.ClientServerTargetChangeBattleTeam)]
public sealed class TargetChangeBattleTeamHandler(BattleTeamService teams, PresenceService presence)
    : PacketHandler<CLIENT_SERVER_TARGET_CHANGE_BATTLE_TEAM>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_SERVER_TARGET_CHANGE_BATTLE_TEAM req)
    {
        SERVER_CLIENT_TARGET_CHANGE_BATTLE_TEAM reply;
        if (presence.Me(ctx) is { } player)
        {
            reply = await teams.SwapAsync(player, req.RequestUserUid, req.TargetSlotA, req.TargetSlotB);
        }
        else
        {
            reply = new SERVER_CLIENT_TARGET_CHANGE_BATTLE_TEAM
            {
                Result = (uint)PacketError.PartyNotFindUser,
                RequestUserUid = req.RequestUserUid,
                TargetSlotA = req.TargetSlotA,
                TargetSlotB = req.TargetSlotB,
            };
        }

        await ctx.SendAsync(PacketType.ServerClientTargetChangeBattleTeam, reply);
    }
}
