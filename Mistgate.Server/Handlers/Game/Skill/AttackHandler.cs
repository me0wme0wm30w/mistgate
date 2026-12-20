using Mistgate.Game.Combat;
using Mistgate.Game.Combat.Passives;
using Mistgate.Game.Skills;
using Mistgate.Game.World;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Skill;

/// <summary>
/// CLIENT_GAME_ATTACK -> GAME_CLIENT_ATTACK to the attacker (with the skill cooldown) and to everyone who can see it,
/// so
/// other players see the skill animation, then applies the hit to the monster targets (CombatService:
/// GAME_CLIENT_STRUCK,
/// SKILL_ATTACK buffs, kill rewards). The first step of a cast goes through SkillCastService (crowd control, silence,
/// cooldown, MP cost) and then fires the caster's "on use" passives (SkillUsePassiveService); a later step must be the next
/// step of that cast (SkillCastService.Continue). A refusal or an unknown skill answers GAME_CLIENT_SKILL_ERROR
/// {result, skill_id} and does nothing else.
/// </summary>
[Packet(PacketType.ClientGameAttack)]
public sealed class AttackHandler(
    WorldService world,
    SkillService skills,
    CombatStateRegistry combat,
    CombatService fight,
    SkillCastService cast,
    SkillUsePassiveService skillUse)
    : PacketHandler<_packet_c_attack>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_attack req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        if (skills.Def(req.Skill) is not { } skill)
        {
            await SendSkillErrorAsync(ctx, (int)PacketError.SkillNotExistSkill, req.Skill);
            return;
        }

        // The first step opens the cast after the use checks (crowd control, silence, cooldown, mana, rage); a later step
        // must be the next step of that cast.
        var step = SkillSteps.StepOf(skill, req.CurSkillStep, req.AttackId);
        var (error, coolTime) = step <= 1
            ? await cast.BeginAsync(characterId, skill, req.Skill)
            : cast.Continue(characterId, skill, req.Skill, step, chain: false);

        if (error != 0)
        {
            await SendSkillErrorAsync(ctx, error, req.Skill);
            return;
        }

        combat.BeginAttack(characterId, req.AttackId);

        var reply = new _packet_s_attack
        {
            Uid = (ulong)characterId,
            State = req.State,
            Skill = req.Skill,
            AttackId = req.AttackId,
            LocStart = req.LocStart,
            LocEnd = req.LocEnd,
            CurSkillStep = req.CurSkillStep,
            Direction = req.AttackDirectionVector,
            CoolTime = coolTime,
        };
        reply.Targets.AddRange(req.Targets);
        await ctx.SendAsync(PacketType.GameClientAttack, reply);

        if (world.Find(characterId) is not { } player) return;

        // the packet's start point only near the server position
        fight.PlaceAttacker(player, skill, req.LocStart);

        await world.BroadcastAsync(player, PacketType.GameClientAttack, reply);

        // the caster's "on use" passives fire once per cast, before its first hits land
        if (step <= 1)
        {
            await skillUse.OnCastAsync(player, req.Skill, DateTime.UtcNow, Random.Shared);
        }

        await fight.HitTargetsAsync(ctx, player, req.Skill, req.CurSkillStep, req.Targets, req.AttackId);
    }

    private static Task SendSkillErrorAsync(PacketContext ctx, int error, int skillId)
    {
        var reply = new GAME_CLIENT_SKILL_ERROR { Result = error, SkillId = skillId };

        return ctx.SendAsync(PacketType.GameClientSkillError, reply);
    }
}
