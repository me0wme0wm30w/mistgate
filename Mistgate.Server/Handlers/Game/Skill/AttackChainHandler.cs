using Mistgate.Game.Combat;
using Mistgate.Game.Skills;
using Mistgate.Game.World;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Skill;

/// <summary>
/// CLIENT_GAME_ATTACK_CHAIN (chained skill step) -> GAME_CLIENT_ATTACK_CHAIN to the attacker and its observers, then
/// the hit on the monster targets (CombatService). The step must go on with the open cast (SkillCastService.Continue);
/// a refusal answers GAME_CLIENT_SKILL_ERROR {result, skill_id} and does nothing else.
/// </summary>
[Packet(PacketType.ClientGameAttackChain)]
public sealed class AttackChainHandler(
    WorldService world,
    SkillService skills,
    CombatStateRegistry combat,
    CombatService fight,
    SkillCastService cast)
    : PacketHandler<CLIENT_GAME_ATTACK_CHAIN>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_ATTACK_CHAIN req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        if (skills.Def(req.Skill) is not { } skill)
        {
            await SendSkillErrorAsync(ctx, (int)PacketError.SkillNotExistSkill, req.Skill);
            return;
        }

        var (error, coolTime) = cast.Continue(characterId, skill, req.Skill, req.CurSkillStep, chain: true);
        if (error != 0)
        {
            await SendSkillErrorAsync(ctx, error, req.Skill);
            return;
        }

        combat.BeginAttack(characterId, req.AttackId);

        var reply = new GAME_CLIENT_ATTACK_CHAIN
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
        reply.TargetList.AddRange(req.TargetList);
        await ctx.SendAsync(PacketType.GameClientAttackChain, reply);

        if (world.Find(characterId) is not { } player) return;

        // the packet's start point only near the server position
        fight.PlaceAttacker(player, skill, req.LocStart);

        await world.BroadcastAsync(player, PacketType.GameClientAttackChain, reply);

        var targets = req.TargetList.Select(target => new _attack_target_info
        {
            Targettype = target.TargetType,
            Targetid = target.TargetUid,
        });
        await fight.HitTargetsAsync(ctx, player, req.Skill, req.CurSkillStep, targets, req.AttackId);
    }

    private static Task SendSkillErrorAsync(PacketContext ctx, int error, int skillId)
    {
        var reply = new GAME_CLIENT_SKILL_ERROR { Result = error, SkillId = skillId };

        return ctx.SendAsync(PacketType.GameClientSkillError, reply);
    }
}
