using Mistgate.Game.Passes;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.BattlePass;

/// <summary>
/// CLIENT_GAME_CHARACTER_BATTLE_PASS_TICKET -> GAME_CLIENT_CHARACTER_BATTLE_PASS_TICKET: owned paid passes of every
/// running battle pass.
/// </summary>
[Packet(PacketType.ClientGameCharacterBattlePassTicket)]
public sealed class CharacterBattlePassTicketHandler(PassService passes)
    : PacketHandler<CLIENT_GAME_CHARACTER_BATTLE_PASS_TICKET>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_BATTLE_PASS_TICKET req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var dates = await passes.BattleDatesAsync(characterId);
        var first = dates.FirstOrDefault();

        var reply = new GAME_CLIENT_CHARACTER_BATTLE_PASS_TICKET
        {
            CharacterBattlePass = first?.CharacterBattlePass ?? 0,
            CharacterBattlePass2 = first?.CharacterBattlePass2 ?? 0,
        };
        reply.CharacterBattlePassDateList.AddRange(dates);

        await ctx.SendAsync(PacketType.GameClientCharacterBattlePassTicket, reply);
    }
}
