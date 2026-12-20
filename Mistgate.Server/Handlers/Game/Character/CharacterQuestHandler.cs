using Mistgate.Domain.Quests;
using Mistgate.Game.Characters;
using Mistgate.Game.Quests;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Character;

/// <summary>
/// CLIENT_GAME_CHARACTER_QUEST -> GAME_CLIENT_CHARACTER_QUEST: active quest steps (finished steps are not listed; stuck
/// steps repaired first).
/// </summary>
[Packet(PacketType.ClientGameCharacterQuest)]
public sealed class CharacterQuestHandler(CharacterService characters, QuestService quests, QuestLogService questLog)
    : PacketHandler<_packet_c_characterQuest>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_characterQuest req)
    {
        if (ctx.Session.CharacterId is { } characterId)
        {
            await quests.RepairAsync(ctx, characterId);
        }

        var character = await Current.LoadAsync(ctx, characters);

        var reply = new _packet_s_characterQuest();
        if (character is not null)
        {
            // The wire state is the row state + 1.
            var activeQuests = character.Quests.Where(quest => quest.State != QuestState.Completed);
            reply.Questinfos.AddRange(activeQuests.Select(questLog.ToWire));
        }

        await ctx.SendAsync(PacketType.GameClientCharacterQuest, reply);
    }
}
