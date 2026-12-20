using Mistgate.Game.Characters;
using Mistgate.Game.Skills;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Login;

/// <summary>CLIENT_GAME_CHARACTER_SKILL_DECK_SLOT_DATA -> skill deck slots and the active deck.</summary>
[Packet(PacketType.ClientGameCharacterSkillDeckSlotData)]
public sealed class CharacterSkillDeckSlotDataHandler(SkillService skills, ProfileService profiles)
    : PacketHandler<CLIENT_GAME_CHARACTER_SKILL_DECK_SLOT_DATA>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_SKILL_DECK_SLOT_DATA req)
    {
        var reply = new GAME_CLIENT_CHARACTER_SKILL_DECK_SLOT_DATA { CurrentDeckId = 1 };

        if (ctx.Session.CharacterId is { } characterId)
        {
            var slots = await skills.DeckAsync(characterId);

            reply.DeckList.AddRange(slots
                .OrderBy(slot => slot.DeckId)
                .ThenBy(slot => slot.SlotId)
                .Select(slot => new _character_skill_deck
                {
                    DeckId = slot.DeckId,
                    SlotId = slot.SlotId,
                    SkillId = slot.SkillId,
                }));

            if (await profiles.FindAsync(characterId) is { } profile)
            {
                reply.CurrentDeckId = profile.CurrentDeckId;
            }
        }

        await ctx.SendAsync(PacketType.GameClientCharacterSkillDeckSlotData, reply);
    }
}
