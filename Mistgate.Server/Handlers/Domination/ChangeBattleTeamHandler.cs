using Mistgate.Game.Characters;
using Mistgate.Game.Party;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Domination;

/// <summary>
/// CLIENT_SERVER_CHANGE_BATTLE_TEAM -> SERVER_CLIENT_CHANGE_BATTLE_TEAM (+ _NOTIFY to the party): move to the other
/// battle team.
/// </summary>
[Packet(PacketType.ClientServerChangeBattleTeam)]
public sealed class ChangeBattleTeamHandler(BattleTeamService teams, PresenceService presence)
    : PacketHandler<CLIENT_SERVER_CHANGE_BATTLE_TEAM>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_SERVER_CHANGE_BATTLE_TEAM req)
    {
        SERVER_CLIENT_CHANGE_BATTLE_TEAM reply;
        if (presence.Me(ctx) is { } player)
        {
            reply = await teams.ChangeAsync(player, req.RequestUserUid);
        }
        else
        {
            reply = new SERVER_CLIENT_CHANGE_BATTLE_TEAM
            {
                Result = (uint)PacketError.PartyNotFindUser,
                RequestUserUid = req.RequestUserUid,
            };
        }

        await ctx.SendAsync(PacketType.ServerClientChangeBattleTeam, reply);
    }
}
