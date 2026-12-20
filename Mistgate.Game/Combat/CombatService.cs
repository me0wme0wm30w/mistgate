using Microsoft.Extensions.DependencyInjection;
using Mistgate.Game.Buffs;
using Mistgate.Game.Combat.Kills;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Combat.Passives;
using Mistgate.Game.Combat.Pvp;
using Mistgate.Game.Instances;
using Mistgate.Game.Skills;
using Mistgate.Game.Stats;
using Mistgate.Game.World;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Game.Combat;

/// <summary>
/// Player -> monster hit resolution: applies the targets of an attack, broadcasts the hits zone-wide, applies the attack
/// step's buffs (self buffs once per attack step, target debuffs per hit), crowd control and the attacker's triggered passives
/// (<see cref="PlayerDamageRegistry"/>, <see cref="PassiveEffectRegistry"/>). A kill goes to
/// <see cref="KillRewardService"/> (EXP share, loot, quest progress) and the instance clear check
/// (<see cref="InstanceClearService"/>). Player targets go to <see cref="PlayerHitService"/>.
/// </summary>
public sealed class CombatService(
    MonsterAiRegistry monsters,
    PassiveEffectRegistry passiveEffects,
    CharacterStatsService stats,
    SkillService skills,
    BuffRegistry buffs,
    KillRewardService killRewards,
    InstanceClearService instanceClear,
    PlayerDamageRegistry damage)
{
    /// <summary>How far from the server position the packet's start point may be, besides the skill's own moves.</summary>
    public const float StartTolerance = 300;

    /// <summary>
    /// The attack's targets: the ones within the step's reach (<see cref="PlayerStrike.InReach"/>), at most its target
    /// count (<see cref="PlayerStrike.MaxTargets"/>) in the packet's order. Player targets go to
    /// <see cref="PlayerHitService"/>; the step's self buffs and rage are the attacker's whatever it hits.
    /// </summary>
    public async Task HitTargetsAsync(
        PacketContext ctx,
        PlayerEntity attacker,
        int skillId,
        uint skillStep,
        IEnumerable<_attack_target_info> targets,
        int attackId = 0)
    {
        if (attacker.Hp <= 0 || monsters.ZoneOf(attacker) is not { } zone)
        {
            return;
        }

        var listed = targets.ToList();
        var strike = await PrepareAsync(attacker, skillId, skillStep, attackId);
        var order = TargetOrder.Of(listed);
        var accepted = AcceptedTargets(zone, strike, listed);

        if (accepted.Any(target => target.Targettype == EntityTypes.User))
        {
            await ctx.Services.GetRequiredService<PlayerHitService>().HitTargetsAsync(zone, strike, accepted);
        }

        foreach (var target in accepted.Where(target => target.Targettype != EntityTypes.User))
        {
            if (zone.Monsters.GetValueOrDefault(target.Targetid) is not { Dead: false } monster)
            {
                continue;
            }

            await HitMonsterAsync(ctx, zone, strike, monster, order.GetValueOrDefault(TargetOrder.Key(target.Targettype, monster.Uid)));
        }

        // the step's AttackRagePoint fills the attacker's dragon rage gauge
        var rage = strike.Effects.Sum(effect => effect.AttackRagePoint);
        var vitals = ctx.Services.GetRequiredService<VitalsRegenRegistry>();
        if (rage > 0 && vitals.AddRage(attacker.CharacterId, rage) is not null)
        {
            // the gauge moves with the attack, not at the next regen tick
            await vitals.PushAsync(attacker);
        }
    }

    /// <summary>
    /// Takes the attack packet's start point as the attacker's position only when it is near the server position: within
    /// <see cref="StartTolerance"/> plus the distance the skill's steps move the caster. Otherwise the server position stays.
    /// </summary>
    public void PlaceAttacker(PlayerEntity attacker, CsvRow skill, _vector3? claimedStart)
    {
        if (claimedStart is null)
        {
            return;
        }

        var moves = SkillSteps.Links(skill)
            .Select(buffs.Data.Attack)
            .OfType<SkillAttackEffect>()
            .Sum(effect => effect.MoveRange);

        if (PlanarMath.Dist(attacker.Position, claimedStart) <= StartTolerance + moves)
        {
            attacker.Position = claimedStart;
        }
    }

    /// <summary>
    /// The listed targets (each once) that are alive in the zone and within the step's reach, at most its target count.
    /// </summary>
    private static List<_attack_target_info> AcceptedTargets(Zone zone, PlayerStrike strike, List<_attack_target_info> targets)
    {
        return targets
            .DistinctBy(target => (target.Targettype, target.Targetid))
            .Where(target => IsInReach(zone, strike, target))
            .Take(strike.MaxTargets)
            .ToList();
    }

    private static bool IsInReach(Zone zone, PlayerStrike strike, _attack_target_info target)
    {
        return target.Targettype switch
        {
            EntityTypes.User => zone.Players.GetValueOrDefault((long)target.Targetid) is { } victim
                && strike.InReach(victim.Position, 0),
            EntityTypes.Monster or 0 => zone.Monsters.GetValueOrDefault(target.Targetid) is { Dead: false } monster
                && strike.InReach(monster.Position, monster.Template.Radius),
            _ => false,
        };
    }

    /// <summary>
    /// An area strike of the attacker (a totem or ground effect) on the monsters it caught: each one is hit as by a skill
    /// attack, without a place in a target list. A dead attacker strikes nothing.
    /// </summary>
    public async Task StrikeMonstersAsync(PacketContext ctx, Zone zone, PlayerStrike strike, IEnumerable<MonsterEntity> caught)
    {
        if (strike.Attacker.Hp <= 0)
        {
            return;
        }

        foreach (var monster in caught.Where(monster => !monster.Dead))
        {
            await HitMonsterAsync(ctx, zone, strike, monster, 0);
        }
    }

    /// <summary>Damage inputs of the attack step; its self buffs go on the attacker.</summary>
    private async Task<PlayerStrike> PrepareAsync(PlayerEntity attacker, int skillId, uint skillStep, int attackId)
    {
        var skill = skills.Def(skillId);

        var attackerStats = await stats.ComputeAsync(attacker.CharacterId);
        if (attackerStats is not null)
        {
            monsters.SetProfile(attacker.CharacterId, attackerStats);
        }

        var fallbackAttack = damage.FallbackAttack(attacker);
        var self = BuffRegistry.Player(attacker.CharacterId);
        var skillLevel = (await skills.FindAsync(attacker.CharacterId, skillId))?.SkillLevel ?? 1;

        // Physical and spell parts of the skill's damage at its level.
        var split = SkillDamage.FromSkill(skill, skillLevel);

        var effects = AttackEffects(skill, skillId, attackId, skillStep);
        var casterAttack = Math.Max(attackerStats?.PhysicalAttack ?? fallbackAttack, attackerStats?.MagicAttack ?? 0);
        var caster = new BuffCaster(
            EntityTypes.User,
            (ulong)attacker.CharacterId,
            casterAttack,
            (uint)(effects.FirstOrDefault()?.AttackId ?? 0));

        var selfBuffs = effects
            .SelectMany(effect => effect.Buffs)
            .Distinct()
            .Where(buffId => buffs.Data.Def(buffId)?.OnSelf == true);

        foreach (var buffId in selfBuffs)
        {
            await buffs.AttachAsync(self, buffId, skillLevel, caster);
        }

        var blind = buffs.HasState(self, BuffEffectId.Blind);

        return new PlayerStrike(
            attacker,
            skillId,
            skillStep,
            attackerStats,
            fallbackAttack,
            split,
            effects,
            skillLevel,
            caster,
            blind)
        {
            AllSkillsBash = buffs.HasState(self, BuffEffectId.AllSkillsBash),
            OwnBuffs = BuffPicture.Of(buffs.List(self)),
        };
    }

    /// <summary>
    /// One target: hit roll and damage through its states, the hit broadcast zone-wide (a miss is a hit with damage 0),
    /// reflect, then the kill or the target debuffs, plus the effects of the attacker's passives that fired on the hit (and on
    /// the kill).
    /// </summary>
    private async Task HitMonsterAsync(PacketContext ctx, Zone zone, PlayerStrike strike, MonsterEntity monster, int index)
    {
        var attacker = strike.Attacker;
        var monsterKey = BuffRegistry.Monster(monster.Uid);

        var facts = new TargetFacts(BuffPicture.Of(buffs.List(monsterKey)), index, buffs.ControlOf(monsterKey));
        var resolved = damage.Resolve(strike, monster, buffs.StatsOf(monsterKey), facts, DateTime.UtcNow, Random.Shared);
        long reflected = 0;
        var dealt = resolved.Roll.Hit ? buffs.AbsorbDamage(monsterKey, resolved.Roll.Damage, monster.Hp, out reflected) : 0;
        var hit = monsters.Damage(monster, attacker.CharacterId, dealt, resolved.Roll.Critical);

        if (hit.Damage <= 0)
        {
            if (!resolved.Roll.Hit && !monster.Dead)
            {
                await SendStruckAsync(zone, strike, monster, hit, null, false);
            }

            return;
        }

        var crowdControl = ApplyCrowdControl(strike, monster, monsterKey, hit);
        await SendStruckAsync(zone, strike, monster, hit, crowdControl, resolved.Bash);
        await passiveEffects.ApplyAsync(attacker, monster, resolved.Procs, hit.Damage);

        if (crowdControl is not null)
        {
            var controlProcs = damage.FireOnControl(strike, crowdControl.CrowdControlType, DateTime.UtcNow, Random.Shared);
            await passiveEffects.ApplyAsync(attacker, monster, controlProcs);
        }

        if (reflected > 0)
        {
            await ReflectAsync(ctx, zone, attacker, monster, reflected);
        }

        if (hit.Killed)
        {
            await buffs.OnDiedAsync(monsterKey);
            await passiveEffects.ApplyAsync(attacker, monster, damage.FireOnKill(strike, DateTime.UtcNow, Random.Shared));
            await killRewards.RewardKillAsync(ctx, attacker, zone, monster);
            await instanceClear.OnMonsterKilledAsync(zone, monster);
            return;
        }

        var targetBuffs = strike.Effects
            .SelectMany(effect => effect.Buffs)
            .Distinct()
            .Where(buffId => buffs.Data.Def(buffId) is { OnSelf: false });

        foreach (var buffId in targetBuffs)
        {
            await buffs.AttachAsync(monster, buffId, strike.SkillLevel, strike.Caster);
        }
    }

    /// <summary>Disables a surviving non-boss monster that resists nothing; returns the crowd control applied, if any.</summary>
    private SkillAttackEffect? ApplyCrowdControl(PlayerStrike strike, MonsterEntity monster, AoiKey monsterKey, DamageResult hit)
    {
        var crowdControl = strike.Effects.FirstOrDefault(effect => effect.Disables);
        if (crowdControl is null || hit.Killed || monster.Template.IsBoss)
        {
            return null;
        }

        if (buffs.HasState(monsterKey, BuffEffectId.SuperArmor, BuffEffectId.ImmuneDebuff))
        {
            return null;
        }

        buffs.Disable(monsterKey, TimeSpan.FromSeconds(crowdControl.CrowdControlTime), crowdControl.CrowdControlType);

        return crowdControl;
    }

    /// <summary>
    /// A player's hit on a monster, zone-wide (<paramref name="crowdControl"/>: the crowd control it applied; <paramref name="bash"/>:
    /// the hit was a bash).
    /// </summary>
    private static async Task SendStruckAsync(
        Zone zone,
        PlayerStrike strike,
        MonsterEntity monster,
        DamageResult hit,
        SkillAttackEffect? crowdControl,
        bool bash)
    {
        var struck = new _packet_s_struck
        {
            Type = EntityTypes.Monster,
            Uid = monster.Uid,
            Skillid = strike.SkillId,
            AttackerType = EntityTypes.User,
            Attacker = (ulong)strike.Attacker.CharacterId,
            Loc = monster.Position,
            Damage = hit.Damage,
            Hp = hit.Hp,
            Critical = hit.Critical,
            Smite = bash,
            AttackerCurSkillStep = strike.SkillStep,
            ServerTimeMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            Crowd = crowdControl?.CrowdControlType ?? 0,
            CctimeMs = crowdControl is null ? 0 : (int)(crowdControl.CrowdControlTime * 1000),
        };

        await zone.SendAllAsync(PacketType.GameClientStruck, struck);
        await zone.SendAllAsync(PacketType.GameClientChangeInfo, monster.ToHpInfo());
    }

    /// <summary>
    /// The attack effects to apply for an attack packet: the one named by the attack id when it belongs to the skill, else the
    /// skill's link for the step; a first step (0/1) that does not resolve takes every effect of the skill (its buffs once).
    /// </summary>
    private List<SkillAttackEffect> AttackEffects(CsvRow? skill, int skillId, int attackId, uint step)
    {
        if (buffs.Data.Attack(attackId) is { } exact && exact.SkillId == skillId)
        {
            return [exact];
        }

        var links = skill is null ? [] : SkillSteps.Links(skill);

        if (links.Length == 0)
        {
            return [];
        }

        if (step >= 2 && step <= links.Length)
        {
            return buffs.Data.Attack(links[step - 1]) is { } stepEffect ? [stepEffect] : [];
        }

        return links.Select(buffs.Data.Attack).OfType<SkillAttackEffect>().ToList();
    }

    /// <summary>
    /// A ricochet state on the monster sends part of the hit back to the attacker; the HP it leaves follows as CHANGE_INFO
    /// (STRUCK only shows the damage).
    /// </summary>
    private async Task ReflectAsync(PacketContext ctx, Zone zone, PlayerEntity attacker, MonsterEntity monster, long reflected)
    {
        var self = BuffRegistry.Player(attacker.CharacterId);

        var absorbed = buffs.AbsorbPlayerDamage(self, reflected, attacker.Hp, out _, out var keepsOneHp);
        var loss = attacker.TakeDamage(absorbed, keepsOneHp ? 1 : 0);
        if (loss.Taken <= 0)
        {
            return;
        }

        var struck = new _packet_s_struck
        {
            Type = EntityTypes.User,
            Uid = (ulong)attacker.CharacterId,
            AttackerType = EntityTypes.Monster,
            Attacker = monster.Uid,
            Loc = attacker.Position,
            Damage = loss.Shown(absorbed),
            Hp = attacker.Hp,
            ServerTimeMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
        };

        await zone.SendAllAsync(PacketType.GameClientStruck, struck);
        await ctx.Services.GetRequiredService<VitalsRegenRegistry>().PushAsync(attacker);

        if (loss.Killed)
        {
            await buffs.OnDiedAsync(self);
            await monsters.PlayerDiedAsync(zone, attacker, EntityTypes.Monster, monster.Uid);
        }
    }
}
