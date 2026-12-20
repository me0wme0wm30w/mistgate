using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Combat.Passives;
using Mistgate.Game.Stats;
using Mistgate.Game.World;

namespace Mistgate.Game.Combat;

/// <summary>
/// Player -> monster damage: the <see cref="DamageFormula"/> roll with the SYSTEM_DATA constants in force, then the triggered
/// passives of the attacker (<see cref="WithPassives"/>, shared with player hits; granted ones plus the skill-only ones of
/// the attack, <see cref="SkillPassiveRegistry"/>) that react to the hit: on attack, target HP thresholds, crit, bash,
/// target carrying a buff, ranged, monster or character target, and the target-state conditions of
/// <see cref="AttackConditions"/>. A hit is a bash when the target carries one of the skill's SmiteBuffID buffs, a "target
/// carries buff" passive fires or the attacker's state makes every skill a bash; a bash takes the bash multiplier. Kill
/// passives fire on the killing hit, crowd-control passives on a hit that inflicts their crowd control. An attacker of the
/// most chaotic grade deals less (<see cref="WithPkPenalty"/>). A totem's strike (<see cref="PlayerStrike.NoPassives"/>)
/// fires no passive.
/// </summary>
public sealed class PlayerDamageRegistry(
    CombatConstantsRegistry constants,
    PassiveTriggerRegistry triggers,
    SkillPassiveRegistry skillPassives,
    StatTableRegistry tables)
{
    private const int MinimumFallbackAttack = 10;

    /// <summary>Accuracy no evasion reaches: the hit chance clamps to certain.</summary>
    private const long UnmissableAccuracy = 1_000_000_000;

    public PlayerHit Resolve(
        PlayerStrike strike,
        MonsterEntity monster,
        IReadOnlyDictionary<int, long>? monsterBuffs,
        DateTime now,
        Random random,
        IReadOnlyCollection<int>? monsterBuffIds = null)
    {
        return Resolve(strike, monster, monsterBuffs, TargetFacts.Of(monsterBuffIds ?? []), now, random);
    }

    /// <summary>
    /// The hit on a monster described by <paramref name="facts"/> (its buffs with stacks and categories, its place in the
    /// target list, the crowd control holding it); its grade and facing come from the monster.
    /// </summary>
    public PlayerHit Resolve(
        PlayerStrike strike,
        MonsterEntity monster,
        IReadOnlyDictionary<int, long>? monsterBuffs,
        TargetFacts facts,
        DateTime now,
        Random random)
    {
        // Blind on the attacker: every hit misses
        if (strike.Blind)
        {
            return new PlayerHit(DamageRoll.Miss, []);
        }

        var roll = DamageFormula.PlayerVsMonster(
            constants.Current,
            random,
            RollStats(strike),
            strike.FallbackAttack,
            strike.Damage,
            monster.Template,
            monsterBuffs);

        var attacker = strike.Attacker.Position;
        var distance = PlanarMath.Dist(attacker, monster.Position);
        var target = new AttackTrigger(false, false, monster.Hp, monster.MaxHp, distance, facts.Buffs.Ids)
        {
            TargetGrade = monster.Template.Grade,
            TargetIndex = facts.Index,
            TargetControl = facts.Control,
            TargetBuffs = facts.Buffs,
            FromBehind = AttackConditions.IsBehind(monster.Position.X, monster.Position.Y, monster.Degree, attacker.X, attacker.Y),
        };

        return WithPassives(strike, roll, target, now, random);
    }

    /// <summary>
    /// The attacker's stats for the hit roll: a skill whose "on use" passives make it always hit ("This skill always hits")
    /// gets an accuracy no evasion reaches, for that skill's attacks only.
    /// </summary>
    public CharacterStats? RollStats(PlayerStrike strike)
    {
        if (strike.Stats is not { } stats || !skillPassives.AlwaysHits(strike.SkillId, strike.SkillLevel))
        {
            return strike.Stats;
        }

        var all = new Dictionary<int, long>(stats.All);
        all[StatusId.Accuracy] = all.GetValueOrDefault(StatusId.Accuracy) + UnmissableAccuracy;

        return stats with { All = all };
    }

    /// <summary>
    /// A landed roll with the attacker's triggered passives applied: the bash check (skill condition, "target carries buff"
    /// passives, the attacker's all-skills-bash state), then the passives reacting to the hit described by
    /// <paramref name="target"/> (its Critical / Bash are filled in here), and the resulting damage multiplier.
    /// </summary>
    public PlayerHit WithPassives(PlayerStrike strike, DamageRoll roll, AttackTrigger target, DateTime now, Random random)
    {
        roll = WithPkPenalty(strike, roll, random);

        if (!roll.Hit || strike.Stats is null || strike.NoPassives)
        {
            return new PlayerHit(roll, []);
        }

        var characterId = strike.Attacker.CharacterId;
        var candidates = Candidates(strike);
        var targetBuffs = target.Target;

        // The skill's bash condition first: a fired "target carries buff" passive turns the hit into a bash.
        var bashProcs = triggers.Fire(
            characterId,
            candidates.Where(PassiveProcs.IsTargetBuff),
            passive => AttackConditions.BashBuffPresent(passive, targetBuffs),
            now,
            random);
        var bash = strike.AllSkillsBash
                   || bashProcs.Count > 0
                   || skillPassives.SmiteBuffs(strike.SkillId).Any(targetBuffs.Has);

        var trigger = target with { Critical = roll.Critical, Bash = bash, OwnBuffs = strike.OwnBuffs };
        var fired = triggers.Fire(
            characterId,
            candidates.Where(passive => !PassiveProcs.IsTargetBuff(passive)),
            passive => PassiveProcs.MatchesAttack(passive, trigger),
            now,
            random);
        fired.InsertRange(0, bashProcs);

        var damage = roll.Damage * Multiplier(strike.Stats, fired, roll.Critical, bash);

        return new PlayerHit(roll with { Damage = (long)Math.Max(1, damage) }, fired, bash);
    }

    /// <summary>
    /// An attacker of the PK penalty grade (SYSTEM_DATA PKPenaltyGrade) deals PKPenaltyDamageMin..Max percent less.
    /// </summary>
    public DamageRoll WithPkPenalty(PlayerStrike strike, DamageRoll roll, Random random)
    {
        var current = constants.Current;
        if (!roll.Hit || current.PkPenaltyGrade <= 0 || strike.Attacker.PkGrade < current.PkPenaltyGrade)
        {
            return roll;
        }

        var min = current.PkPenaltyDamageMin;
        var cut = min + random.NextDouble() * Math.Max(0, current.PkPenaltyDamageMax - min);

        return roll with { Damage = (long)Math.Max(1, roll.Damage * (100 - cut) / 100) };
    }

    /// <summary>
    /// The attacker's kill passives that fire on the killing hit: any kill (222), plus character kills (226) when the
    /// victim is a character.
    /// </summary>
    public List<ConditionalPassive> FireOnKill(PlayerStrike strike, DateTime now, Random random, bool character = false)
    {
        if (strike.Stats is null || strike.NoPassives)
        {
            return [];
        }

        var kills = Candidates(strike).Where(character ? PassiveProcs.IsCharacterKill : PassiveProcs.IsKill);

        return triggers.Fire(strike.Attacker.CharacterId, kills, _ => true, now, random);
    }

    /// <summary>The attacker's passives that fire when its hit inflicts crowd control <paramref name="controlType"/> (224).</summary>
    public List<ConditionalPassive> FireOnControl(PlayerStrike strike, int controlType, DateTime now, Random random)
    {
        if (strike.Stats is null || strike.NoPassives || controlType <= 0)
        {
            return [];
        }

        var candidates = Candidates(strike).Where(PassiveProcs.IsControlDealt);

        return triggers.Fire(strike.Attacker.CharacterId, candidates, passive => passive.ConditionValue1 == controlType, now, random);
    }

    /// <summary>Attack used when the character's stats cannot be computed: the better attack of its level.</summary>
    public int FallbackAttack(PlayerEntity attacker)
    {
        var level = tables.LevelRow(attacker.ClassId, attacker.Level);
        var levelAttack = Math.Max(level?.Int("PhysicalAttack") ?? 0, level?.Int("MagicAttack") ?? 0);

        return Math.Max(MinimumFallbackAttack, levelAttack);
    }

    /// <summary>The attacker's granted triggered passives plus the skill-only ones of this attack.</summary>
    private List<ConditionalPassive> Candidates(PlayerStrike strike)
    {
        var attackIds = strike.Effects.Select(effect => effect.AttackId);
        var skillOnly = skillPassives.SkillOnly(strike.SkillId, strike.SkillLevel, attackIds, strike.OwnBuffs);

        return (strike.Stats?.ConditionalPassives ?? []).Concat(skillOnly).ToList();
    }

    /// <summary>
    /// Damage multiplier of the fired passives (+DMG on the hit, +crit DMG on a crit) and of a bash (Bash ATK DMG Boost plus
    /// the bash damage of the fired passives).
    /// </summary>
    private double Multiplier(CharacterStats stats, List<ConditionalPassive> fired, bool critical, bool bash)
    {
        var multiplier = 1 + PassiveProcs.DamageBonus(fired);

        if (critical)
        {
            multiplier *= 1 + PassiveProcs.CriticalBonus(fired);
        }

        if (bash)
        {
            var bashAmplify = stats.Get(StatusId.SmiteSkillDamage) + PassiveProcs.BashAmplify(fired);
            multiplier *= DamageFormula.BashMultiplier(constants.Current, bashAmplify);
        }

        return multiplier;
    }
}
