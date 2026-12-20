using Mistgate.Game.DeadValley;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.DeadValley;

/// <summary>
/// CLIENT_GAME_DEADVALLEY_BATTLE_INFO_DETAIL (60702): details of the character's Dead Valley battles this season. The
/// current client never sends it and it has no message or reply id of its own, so it carries the (empty)
/// CLIENT_GAME_DEADVALLEY_BATTLE_LOG request and is answered with the full battle records (time, rank, points, kills,
/// deaths) as GAME_CLIENT_DEADVALLEY_BATTLE_LOG.
/// </summary>
[Packet(PacketType.ClientGameDeadvalleyBattleInfoDetail)]
public sealed class DeadvalleyBattleInfoDetailHandler(DeadValleyService valley)
    : PacketHandler<CLIENT_GAME_DEADVALLEY_BATTLE_LOG>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_DEADVALLEY_BATTLE_LOG req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var reply = new GAME_CLIENT_DEADVALLEY_BATTLE_LOG();
        reply.DeadValleyBattleLogList.AddRange(await valley.LogAsync(characterId));

        await ctx.SendAsync(PacketType.GameClientDeadvalleyBattleLog, reply);
    }
}
