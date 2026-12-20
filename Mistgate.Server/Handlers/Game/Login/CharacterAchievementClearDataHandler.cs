using Mistgate.Game.Achievements;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Login;

/// <summary>CLIENT_GAME_CHARACTER_ACHIEVEMENT_CLEAR_DATA -> highest claimed grade per achievement group.</summary>
[Packet(PacketType.ClientGameCharacterAchievementClearData)]
public sealed class CharacterAchievementClearDataHandler(AchievementService achievements)
    : PacketHandler<CLIENT_GAME_CHARACTER_ACHIEVEMENT_CLEAR_DATA>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_ACHIEVEMENT_CLEAR_DATA req)
    {
        var reply = new GAME_CLIENT_CHARACTER_ACHIEVEMENT_CLEAR_DATA();

        if (ctx.Session.CharacterId is { } characterId)
        {
            reply.CharacterAchievementCompleteList.AddRange(await achievements.CompletedAsync(characterId));
        }

        await ctx.SendAsync(PacketType.GameClientCharacterAchievementClearData, reply);
    }
}
