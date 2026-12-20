using Mistgate.Game.DeadValley;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.DeadValley;

/// <summary>
/// CLIENT_GAME_DEADVALLEY_BATTLE_LOG -> GAME_CLIENT_DEADVALLEY_BATTLE_LOG: own battle history this season.
/// </summary>
[Packet(PacketType.ClientGameDeadvalleyBattleLog)]
public sealed class DeadvalleyBattleLogHandler(DeadValleyService valley)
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
