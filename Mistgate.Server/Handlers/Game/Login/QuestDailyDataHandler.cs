using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Login;

/// <summary>
/// CLIENT_GAME_QUEST_DAILY_DATA: daily quests are part of the regular quest lists; no reply id exists.
/// </summary>
[Packet(PacketType.ClientGameQuestDailyData)]
public sealed class QuestDailyDataHandler(CharacterService characters)
    : PacketHandler<_packet_c_character_quest_daily_data>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_character_quest_daily_data req)
    {
        // The client has no reply id for this request: validate the session's character, nothing else to send.
        if (ctx.Session.CharacterId is { } characterId && await characters.FindAsync(characterId) is null)
        {
            ctx.Log.LogWarning("login data: {Request} for unknown character {Id}", ctx.Request, characterId);
        }
    }
}
