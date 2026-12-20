using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Character;

/// <summary>CLIENT_GAME_CHARACTER_SKILL -> GAME_CLIENT_CHARACTER_SKILL (learned skills).</summary>
[Packet(PacketType.ClientGameCharacterSkill)]
public sealed class CharacterSkillHandler(CharacterService characters) : PacketHandler<_packet_c_characterSkill>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_characterSkill req)
    {
        var character = await Current.LoadAsync(ctx, characters);

        var reply = new _packet_s_characterSkill();
        if (character is not null)
        {
            reply.Skillinfos.AddRange(character.Skills.Select(skill => new _character_skill
            {
                SkillIndex = skill.SkillIndex,
                SkillLevel = skill.SkillLevel,
            }));
        }

        await ctx.SendAsync(PacketType.GameClientCharacterSkill, reply);
    }
}
