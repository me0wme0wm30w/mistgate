using Mistgate.Game.Combat;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Skill;

/// <summary>
/// CLIENT_GAME_SKILL_NON_TARGET_GUILD_LIST: guilds the player's area skills must not hit. Stored in combat state. No
/// reply.
/// </summary>
[Packet(PacketType.ClientGameSkillNonTargetGuildList)]
public sealed class SkillNonTargetGuildListHandler(CombatStateRegistry combat)
    : PacketHandler<CLIENT_GAME_SKILL_NON_TARGET_GUILD_LIST>
{
    public override Task HandleAsync(PacketContext ctx, CLIENT_GAME_SKILL_NON_TARGET_GUILD_LIST req)
    {
        if (ctx.Session.CharacterId is { } characterId)
        {
            combat.SetNonTargetGuilds(characterId, req.GuildUidList);
        }

        return Task.CompletedTask;
    }
}
