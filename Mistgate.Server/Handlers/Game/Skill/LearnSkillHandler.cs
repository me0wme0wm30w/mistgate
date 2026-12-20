using Mistgate.Game.Skills;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Skill;

/// <summary>
/// CLIENT_GAME_LEARN_SKILL -> GAME_CLIENT_LEARN_SKILL (+ consumed skill book), or GAME_CLIENT_SKILL_ERROR when the
/// skill is
/// unknown, of another class, above the character level, already learned or the book is missing. Book stacks beyond the
/// one the reply carries follow as CHANGE_ITEM_STACK; the new skill's combat point and passives follow as CHANGE_STAT.
/// </summary>
[Packet(PacketType.ClientGameLearnSkill)]
public sealed class LearnSkillHandler(SkillService skills, CharacterStatsService stats) : PacketHandler<_packet_c_learnSkill>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_learnSkill req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        var learned = await skills.LearnAsync(characterId, req.Skillindex);
        if (learned.Error != 0)
        {
            var error = new GAME_CLIENT_SKILL_ERROR { Result = learned.Error, SkillId = req.Skillindex };
            await ctx.SendAsync(PacketType.GameClientSkillError, error);
            return;
        }

        var reply = new _packet_s_learnSkill
        {
            Skillindex = req.Skillindex,
            DelItemInfo = learned.Deleted.FirstOrDefault(),
        };
        await ctx.SendAsync(PacketType.GameClientLearnSkill, reply);

        foreach (var stack in learned.Deleted.Skip(1))
        {
            var change = new _packet_s_change_item_stack { ItemInfo = stack, IsInvenUse = true };
            await ctx.SendAsync(PacketType.GameClientChangeItemStack, change);
        }

        await stats.PushAsync(ctx, characterId);
    }
}
