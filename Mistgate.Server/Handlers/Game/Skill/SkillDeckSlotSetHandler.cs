using Mistgate.Game.Skills;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Skill;

/// <summary>
/// CLIENT_GAME_SKILL_DECK_SLOT_SET -> GAME_CLIENT_SKILL_DECK_SLOT_SET: place a learned skill in a deck slot.
/// </summary>
[Packet(PacketType.ClientGameSkillDeckSlotSet)]
public sealed class SkillDeckSlotSetHandler(SkillService skills) : PacketHandler<CLIENT_GAME_SKILL_DECK_SLOT_SET>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_SKILL_DECK_SLOT_SET req)
    {
        var result = ctx.Session.CharacterId is { } characterId
            ? await skills.SetSlotAsync(characterId, req.DeckId, req.SlotId, req.SkillId)
            : (int)PacketError.CommonNotExistsCharacter;

        var reply = new GAME_CLIENT_SKILL_DECK_SLOT_SET
        {
            Result = result,
            Deck = new _character_skill_deck
            {
                DeckId = req.DeckId,
                SlotId = req.SlotId,
                SkillId = result == 0 ? req.SkillId : 0,
            },
        };
        await ctx.SendAsync(PacketType.GameClientSkillDeckSlotSet, reply);
    }
}
