using Mistgate.Game.Duel;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Duel;

/// <summary>
/// CLIENT_GAME_DUEL_GIVEUP: forfeit the running duel — GAME_CLIENT_DUEL_END (opponent wins) to both sides, the duel
/// cooldown, then their own PK modes again.
/// </summary>
[Packet(PacketType.ClientGameDuelGiveup)]
public sealed class DuelGiveupHandler(DuelService duels) : PacketHandler<CLIENT_GAME_DUEL_GIVEUP>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_DUEL_GIVEUP req)
    {
        if (ctx.Session.CharacterId is not { } characterId || duels.Opponent(characterId) is not { } winner)
        {
            return;
        }

        await duels.FinishAsync(winner, characterId);
    }
}
