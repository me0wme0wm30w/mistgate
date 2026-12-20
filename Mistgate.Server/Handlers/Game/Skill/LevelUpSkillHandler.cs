using Mistgate.Game.Achievements;
using Mistgate.Game.Skills;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Skill;

/// <summary>
/// CLIENT_GAME_LEVEL_UP_SKILL -> GAME_CLIENT_LEVEL_UP_SKILL with the paid currencies and consumed materials
/// (SKILL_COST of the skill's cost group), or GAME_CLIENT_SKILL_ERROR. A level-up counts on the skill enhancement
/// play-data counter.
/// </summary>
[Packet(PacketType.ClientGameLevelUpSkill)]
public sealed class LevelUpSkillHandler(SkillService skills, CharacterStatsService stats, PlayDataService playData)
    : PacketHandler<_packet_c_levelUpSkill>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_levelUpSkill req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        var levelUp = await skills.LevelUpAsync(characterId, req.Skillindex);
        if (levelUp.Error != 0)
        {
            var error = new GAME_CLIENT_SKILL_ERROR { Result = levelUp.Error, SkillId = req.Skillindex };
            await ctx.SendAsync(PacketType.GameClientSkillError, error);
            return;
        }

        var reply = new _packet_s_levelUpSkill
        {
            Skillindex = req.Skillindex,
            DelItemInfo = levelUp.Deleted.FirstOrDefault(),
        };
        reply.Costinfo.AddRange(levelUp.Costs);
        reply.DelItemList.AddRange(levelUp.Deleted);
        await ctx.SendAsync(PacketType.GameClientLevelUpSkill, reply);
        await playData.RecordAsync(ctx, characterId, PlayDataEvents.SkillEnhanced());

        if (ctx.Session.CharacterId is { } statsCharacterId)
        {
            await stats.PushAsync(ctx, statsCharacterId);
        }
    }
}
