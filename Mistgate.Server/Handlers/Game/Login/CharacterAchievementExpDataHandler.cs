using Mistgate.Game.Achievements;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Login;

/// <summary>
/// CLIENT_GAME_CHARACTER_ACHIEVEMENT_EXP_DATA (60105) -> GAME_CLIENT_CHARACTER_ACHIEVEMENT_EXP_DATA (13121). The enum id
/// was renamed from ..._POINT_DATA: its messages are the otherwise unused CLIENT_GAME_CHARACTER_ACHIEVEMENT_POINT_DATA
/// {uid} / GAME_CLIENT_CHARACTER_ACHIEVEMENT_POINT_DATA {uid, achievement_exp}. The reply carries the character's
/// achievement exp (sum of ACHIEVEMENT.RewardAchievementExp over claimed achievements). The client accepts 13121 but
/// ignores the payload, and the current client never sends 60105.
/// </summary>
[Packet(PacketType.ClientGameCharacterAchievementExpData)]
public sealed class CharacterAchievementExpDataHandler(AchievementService achievements)
    : PacketHandler<CLIENT_GAME_CHARACTER_ACHIEVEMENT_POINT_DATA>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_ACHIEVEMENT_POINT_DATA req)
    {
        var characterId = ctx.Session.CharacterId ?? 0;
        var reply = new GAME_CLIENT_CHARACTER_ACHIEVEMENT_POINT_DATA { Uid = (ulong)characterId };

        if (characterId != 0)
        {
            reply.AchievementExp = await achievements.ExpAsync(characterId);
        }

        await ctx.SendAsync(PacketType.GameClientCharacterAchievementExpData, reply);
    }
}
