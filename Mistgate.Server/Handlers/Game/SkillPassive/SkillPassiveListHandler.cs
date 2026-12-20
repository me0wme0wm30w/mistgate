using Mistgate.Game.Skills;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.SkillPassive;

/// <summary>
/// CLIENT_GAME_SKILL_PASSIVE_LIST -> GAME_CLIENT_SKILL_PASSIVE_LIST: passives granted by the learned skills.
/// </summary>
[Packet(PacketType.ClientGameSkillPassiveList)]
public sealed class SkillPassiveListHandler(SkillService skills) : PacketHandler<_packet_c_skill_passive_list>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_skill_passive_list req)
    {
        var reply = new _packet_s_skill_passive_list();

        if (ctx.Session.CharacterId is { } characterId)
        {
            reply.PassiveInfos.AddRange(await skills.PassivesAsync(characterId));
        }

        await ctx.SendAsync(PacketType.GameClientSkillPassiveList, reply);
    }
}
