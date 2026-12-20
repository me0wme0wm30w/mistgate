using Mistgate.Game.Skills;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.SkillPassive;

/// <summary>
/// CLIENT_GAME_SKILL_PASSIVE_GROUP_LIST -> GAME_CLIENT_SKILL_PASSIVE_GROUP_LIST: one entry per passive group the
/// character
/// has passives in (SKILL_PASSIVE.PassiveGroupID), at group level 1.
/// </summary>
[Packet(PacketType.ClientGameSkillPassiveGroupList)]
public sealed class SkillPassiveGroupListHandler(SkillService skills)
    : PacketHandler<CLIENT_GAME_SKILL_PASSIVE_GROUP_LIST>
{
    private const int GroupLevel = 1;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_SKILL_PASSIVE_GROUP_LIST req)
    {
        var reply = new GAME_CLIENT_SKILL_PASSIVE_GROUP_LIST();

        if (ctx.Session.CharacterId is { } characterId)
        {
            var passives = await skills.PassivesAsync(characterId);
            var groups = passives
                .Where(passive => passive.GroupId > 0)
                .Select(passive => passive.GroupId)
                .Distinct()
                .Select(groupId => new _skill_passive_group { GroupId = groupId, Level = GroupLevel });

            reply.GroupInfos.AddRange(groups);
        }

        await ctx.SendAsync(PacketType.GameClientSkillPassiveGroupList, reply);
    }
}
