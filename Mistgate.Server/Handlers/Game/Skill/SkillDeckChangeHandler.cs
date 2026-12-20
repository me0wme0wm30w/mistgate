using Mistgate.Game.Characters;
using Mistgate.Game.Skills;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Skill;

/// <summary>
/// CLIENT_GAME_SKILL_DECK_CHANGE -> GAME_CLIENT_SKILL_DECK_CHANGE: switch the active skill deck (persisted).
/// </summary>
[Packet(PacketType.ClientGameSkillDeckChange)]
public sealed class SkillDeckChangeHandler(ProfileService profiles) : PacketHandler<CLIENT_GAME_SKILL_DECK_CHANGE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_SKILL_DECK_CHANGE req)
    {
        var reply = new GAME_CLIENT_SKILL_DECK_CHANGE { DeckId = req.DeckId };

        if (ctx.Session.CharacterId is not { } characterId)
        {
            reply.Result = (int)PacketError.CommonNotExistsCharacter;
        }
        else if (req.DeckId is < 1 or > SkillService.MaxDecks)
        {
            reply.Result = (int)PacketError.SkillDeckWrongDeckIndex;
        }
        else
        {
            var profile = await profiles.GetAsync(characterId);
            profile.CurrentDeckId = req.DeckId;
            await profiles.SaveAsync();
        }

        await ctx.SendAsync(PacketType.GameClientSkillDeckChange, reply);
    }
}
