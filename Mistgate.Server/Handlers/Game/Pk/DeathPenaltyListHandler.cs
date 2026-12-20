using Mistgate.Game.Characters;
using Mistgate.Game.PlayerKill;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Pk;

/// <summary>CLIENT_GAME_DEATH_PENALTY_LIST -> GAME_CLIENT_DEATH_PENALTY_LIST: unrecovered experience losses.</summary>
[Packet(PacketType.ClientGameDeathPenaltyList)]
public sealed class DeathPenaltyListHandler(PlayerKillService playerKill, CharacterService characters)
    : PacketHandler<CLIENT_GAME_DEATH_PENALTY_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_DEATH_PENALTY_LIST req)
    {
        var reply = new GAME_CLIENT_DEATH_PENALTY_LIST();

        if (ctx.Session.CharacterId is { } characterId && await characters.FindAsync(characterId) is { } character)
        {
            var penalties = await playerKill.PenaltiesAsync(characterId);
            var views = penalties.Select(penalty => playerKill.View(penalty, character.WorldId));
            reply.DeathPenaltyList.AddRange(views);
        }

        await ctx.SendAsync(PacketType.GameClientDeathPenaltyList, reply);
    }
}
