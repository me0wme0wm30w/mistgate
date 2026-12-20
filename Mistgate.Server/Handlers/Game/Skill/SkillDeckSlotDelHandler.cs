using Mistgate.Game.Skills;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Skill;

/// <summary>CLIENT_GAME_SKILL_DECK_SLOT_DEL -> GAME_CLIENT_SKILL_DECK_SLOT_DEL: empty a deck slot.</summary>
[Packet(PacketType.ClientGameSkillDeckSlotDel)]
public sealed class SkillDeckSlotDelHandler(SkillService skills) : PacketHandler<CLIENT_GAME_SKILL_DECK_SLOT_DEL>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_SKILL_DECK_SLOT_DEL req)
    {
        var result = ctx.Session.CharacterId is { } characterId
            ? await skills.ClearSlotAsync(characterId, req.DeckId, req.SlotId)
            : (int)PacketError.CommonNotExistsCharacter;

        var reply = new GAME_CLIENT_SKILL_DECK_SLOT_DEL
        {
            Result = result,
            DeckId = req.DeckId,
            SlotId = req.SlotId,
        };
        await ctx.SendAsync(PacketType.GameClientSkillDeckSlotDel, reply);
    }
}
