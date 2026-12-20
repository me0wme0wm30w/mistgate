using Mistgate.Game.Characters;
using Mistgate.Game.Phases;
using Mistgate.Game.Skills;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.CharacterPhase;

/// <summary>
/// CLIENT_GAME_CHARACTER_PHASE_INFO -> GAME_CLIENT_CHARACTER_PHASE_INFO: origin class, unlocked phases (with their
/// class skills) and last switch time.
/// </summary>
[Packet(PacketType.ClientGameCharacterPhaseInfo)]
public sealed class CharacterPhaseInfoHandler(
    PhaseService phases,
    CharacterService characters,
    ProfileService profiles,
    SkillService skills)
    : PacketHandler<CLIENT_GAME_CHARACTER_PHASE_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_PHASE_INFO req)
    {
        var reply = new GAME_CLIENT_CHARACTER_PHASE_INFO();

        if (ctx.Session.CharacterId is { } characterId && await characters.FindAsync(characterId) is { } character)
        {
            reply.OriginClass = await phases.OriginAsync(characterId, character.ClassId);
            reply.UpdatePhaseTime = (await profiles.FindAsync(characterId))?.PhaseUpdatedAt ?? 0;

            var learned = await skills.LearnedAsync(characterId);
            foreach (var phase in await phases.OpenAsync(characterId))
            {
                var phaseSkills = learned
                    .Where(skill => skills.Def(skill.SkillIndex)?.Int("ClassId") == phase.PhaseClass)
                    .Select(skill => new _character_skill
                    {
                        SkillIndex = skill.SkillIndex,
                        SkillLevel = skill.SkillLevel,
                    });

                var info = new _character_phase_info { OpenPhaseClass = phase.PhaseClass };
                info.CharacterSkill.AddRange(phaseSkills);
                reply.OpenPhaseInfo.Add(info);
            }
        }

        await ctx.SendAsync(PacketType.GameClientCharacterPhaseInfo, reply);
    }
}
