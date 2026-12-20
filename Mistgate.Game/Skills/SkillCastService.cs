using Mistgate.Game.Buffs;
using Mistgate.Game.Combat;
using Mistgate.Game.DeadValley;
using Mistgate.Game.Stats;
using Mistgate.Game.World;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.Skills;

/// <summary>
/// Use checks and costs of an active skill, and the steps of its cast.
/// The first step of an attack (<see cref="BeginAsync"/>) runs the checks in the client's own error order:
///  - dead / unknown -> cannot use;
///  - not learned (and not one of the class's normal attacks or evades, nor in Dead Valley one of the class's preset
///    skills, cast at its preset level) -> not learned;
///  - crowd controlled (stun / knock-down) -> cannot use under crowd control, unless the skill is usable under control;
///  - silenced -> cannot use for every skill but the normal attack;
///  - cooling down -> cooltime (base plus per-level cooltime, cut by the cooltime-reduction stat). Normal attacks have no
///    cooldown; their steps are paced instead (<see cref="SkillSteps.NormalAttackPace"/>), a faster one is "cooltime" too;
///  - mana-cost skills -> mana shortage. The cost is scaled by the character's mana-cost base and cut by the
///    mana-cost-reduction stat; it is spent from <see cref="VitalsRegenRegistry"/> and pushed to the client.
///  - rage-cost skills (the class Ultimate: SkillCostType / SkillCostType_1 3, SkillCost / SkillCost_1) -> rage shortage;
///    the dragon rage gauge (<see cref="VitalsRegenRegistry"/>) is spent with the mana and pushed to the client.
/// A first step that passes opens the cast (<see cref="OpenCast"/>). A later step or a chain (<see cref="Continue"/>)
/// is accepted only for the open cast of the same skill (a chain may also go on with the skill's ChainSkillID), for a
/// step number within the skill's AttackLink count not accepted yet in this cast (any order: a repeated step is refused,
/// a skipped or reordered one is not) and before its animation is over; it is refused with "next attack link" otherwise. Every step checks death, crowd control and silence again; it costs nothing more.
/// </summary>
public sealed class SkillCastService(
    SkillService skills,
    CombatStateRegistry combat,
    VitalsRegenRegistry vitals,
    BuffRegistry buffs,
    WorldService world,
    GameTables data,
    DeadValleyRulesRegistry deadValley,
    TimeProvider time)
{
    public const int CostTypeMana = 2;
    public const int CostTypeRage = 3;

    private const int StatusCoolTimeReduction = 95;
    private const int StatusManaCostReduction = 97;
    private const int StatusManaCost = 19;

    private const int NormalAttackSkillType = 0;
    private const int EvadeSkillType = 2;
    private const int UsableUnderControl = 1;
    private const int RatioBase = 10000;
    private const int MaxReductionRatio = 9000;
    private const int LevelRowsPerClass = 1000;
    private const int MillisecondsPerSecond = 1000;

    /// <summary>How long after its animation a cast still takes its steps (latency).</summary>
    private static readonly TimeSpan CastSlack = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Skills every character of the class has without learning them: its normal attack chain (SkillType 0) and its evades
    /// (SkillType 2, the unnamed level-1 dash skills x9010 / x9011).
    /// </summary>
    public static bool AlwaysAvailable(CsvRow definition, int classId)
    {
        var skillClass = definition.Int("ClassId");
        var basic = definition.Int("SkillType") is NormalAttackSkillType or EvadeSkillType;

        return basic && (skillClass == 0 || skillClass == classId);
    }

    /// <summary>
    /// First step of a cast: validate, start the cooldown, pay the costs and open the cast. Returns (0 | PacketError,
    /// cooldown ms).
    /// </summary>
    public async Task<(int Result, int CoolMs)> BeginAsync(long characterId, CsvRow definition, int skillId)
    {
        if (world.Find(characterId) is not { Hp: > 0 } player)
        {
            return ((int)PacketError.SkillCannotUse, 0);
        }

        if (await CastLevelAsync(player, definition, skillId) is not { } level)
        {
            return ((int)PacketError.SkillNotLearn, 0);
        }

        var stats = buffs.LastStats(characterId);
        var coolMs = CoolTimeMs(definition, level, stats);
        var now = time.GetUtcNow();

        var controlError = ControlError(characterId, definition);
        if (controlError != 0)
        {
            return (controlError, 0);
        }

        if (IsCooling(characterId, definition, skillId, now))
        {
            return ((int)PacketError.SkillCooltime, coolMs);
        }

        var costError = await PayAsync(player, definition, level, stats);
        if (costError != 0)
        {
            return (costError, coolMs);
        }

        combat.TryUse(characterId, skillId, TimeSpan.FromMilliseconds(coolMs));
        combat.SetCast(characterId, new OpenCast(skillId, [1], now, now));

        return (0, coolMs);
    }

    /// <summary>
    /// A later step (<paramref name="step"/> 2 or more) or a chain (<paramref name="chain"/>) of the open cast. Returns
    /// (0 | PacketError, the skill's cooldown ms).
    /// </summary>
    public (int Result, int CoolMs) Continue(long characterId, CsvRow definition, int skillId, uint step, bool chain)
    {
        var coolMs = (int)(definition.Float("Cooltime") * MillisecondsPerSecond);
        var now = time.GetUtcNow();

        if (combat.Cast(characterId) is not { } cast || !IsNextStep(cast, definition, skillId, step, chain, now))
        {
            return ((int)PacketError.SkillNextAttackLink, coolMs);
        }

        if (world.Find(characterId) is not { Hp: > 0 })
        {
            return ((int)PacketError.SkillCannotUse, coolMs);
        }

        var controlError = ControlError(characterId, definition);
        if (controlError != 0)
        {
            return (controlError, coolMs);
        }

        if (IsNormalAttack(definition) && now - cast.LastStepAt < SkillSteps.NormalAttackPace(definition))
        {
            return ((int)PacketError.SkillCooltime, coolMs);
        }

        combat.SetCast(characterId, cast with { SkillId = skillId, Steps = cast.Steps.Add(step), LastStepAt = now });

        return (0, coolMs);
    }

    public int ManaCost(CsvRow definition, int skillLevel, int charLevel, int classId, CharacterStats? stats)
    {
        if (definition.Int("SkillCostType") != CostTypeMana)
        {
            return 0;
        }

        var levelCosts = BuffDataRegistry.Ints(definition["AddSkillCost"]);
        var levelCost = levelCosts.Length == 0 ? 0 : levelCosts[Math.Clamp(skillLevel - 1, 0, levelCosts.Length - 1)];
        long cost = definition.Long("SkillCost") + levelCost;

        var levelRow = data.Table("LEVEL").Find("RowId", classId * LevelRowsPerClass + Math.Max(1, charLevel));
        var manaCostBase = (levelRow?.Long("ManaCost") ?? 0) + (stats?.Get(StatusManaCost) ?? 0);

        if (manaCostBase <= 0)
        {
            manaCostBase = RatioBase;
        }

        cost = cost * manaCostBase / RatioBase;

        if (stats is not null)
        {
            var reduction = Math.Clamp(stats.Get(StatusManaCostReduction), 0, MaxReductionRatio);
            cost = cost * (RatioBase - reduction) / RatioBase;
        }

        return (int)Math.Clamp(cost, 0, int.MaxValue);
    }

    /// <summary>The dragon rage a skill costs: the SkillCost(_1) of its rage cost column.</summary>
    public static int RageCost(CsvRow definition)
    {
        if (definition.Int("SkillCostType") == CostTypeRage)
        {
            return Math.Max(0, definition.Int("SkillCost"));
        }

        return definition.Int("SkillCostType_1") == CostTypeRage ? Math.Max(0, definition.Int("SkillCost_1")) : 0;
    }

    private static bool IsNormalAttack(CsvRow definition) => definition.Int("SkillType") == NormalAttackSkillType;

    /// <summary>The level the skill is cast at; null when the character may not cast it.</summary>
    private async Task<int?> CastLevelAsync(PlayerEntity player, CsvRow definition, int skillId)
    {
        var skill = await skills.FindAsync(player.CharacterId, skillId);
        var presetLevel = deadValley.IsValley(player.StageId) ? deadValley.PresetSkillLevel(player.ClassId, skillId) : 0;

        if (skill is null && presetLevel == 0 && !AlwaysAvailable(definition, player.ClassId))
        {
            return null;
        }

        return presetLevel > 0 ? presetLevel : Math.Max(1, skill?.SkillLevel ?? 1);
    }

    /// <summary>Crowd control (unless the skill is usable under control) and silence (all but the normal attack).</summary>
    private int ControlError(long characterId, CsvRow definition)
    {
        var buffKey = BuffRegistry.Player(characterId);

        if (buffs.IsDisabled(buffKey) && definition.Int("StateConUse") != UsableUnderControl)
        {
            return (int)PacketError.SkillCannotUseCrowdControl;
        }

        if (!IsNormalAttack(definition) && buffs.HasState(buffKey, BuffEffectId.Silence))
        {
            return (int)PacketError.SkillCannotUseSilence;
        }

        return 0;
    }

    /// <summary>
    /// A skill on cooldown; a normal attack restarted sooner after its own last step than its pace (the next skill of the
    /// combo is never held back).
    /// </summary>
    private bool IsCooling(long characterId, CsvRow definition, int skillId, DateTimeOffset now)
    {
        if (!IsNormalAttack(definition))
        {
            return combat.IsCooling(characterId, skillId);
        }

        if (combat.Cast(characterId) is not { } previous || skills.Def(previous.SkillId) is not { } previousDefinition)
        {
            return false;
        }

        // the next skill of the basic-attack combo follows at once; only restarting the same one is paced
        return previous.SkillId == skillId
            && IsNormalAttack(previousDefinition)
            && now - previous.LastStepAt < SkillSteps.NormalAttackPace(previousDefinition);
    }

    /// <summary>Spends the mana and rage the skill costs; returns 0 or the shortage error.</summary>
    private async Task<int> PayAsync(PlayerEntity player, CsvRow definition, int level, CharacterStats? stats)
    {
        var characterId = player.CharacterId;
        var mana = ManaCost(definition, level, player.Level, player.ClassId, stats);
        var rage = RageCost(definition);

        if (rage > 0 && vitals.Find(characterId) is { } gauge && gauge.Rage < rage)
        {
            return (int)PacketError.SkillShortageRage;
        }

        if (mana > 0 && !vitals.TrySpendMana(characterId, mana))
        {
            return (int)PacketError.SkillShortageMana;
        }

        if (rage > 0 && !vitals.TrySpendRage(characterId, rage))
        {
            vitals.AddMana(characterId, mana);
            return (int)PacketError.SkillShortageRage;
        }

        if (mana > 0 || rage > 0)
        {
            await vitals.PushAsync(player);
        }

        return 0;
    }

    /// <summary>
    /// Whether <paramref name="step"/> of <paramref name="skillId"/> goes on with the open cast: same skill (or, for a chain,
    /// the cast skill's ChainSkillID), a step number within the skill's steps not accepted yet in this cast, and before the
    /// cast's animation is over.
    /// </summary>
    private bool IsNextStep(OpenCast cast, CsvRow definition, int skillId, uint step, bool chain, DateTimeOffset now)
    {
        if (skills.Def(cast.SkillId) is not { } castDefinition)
        {
            return false;
        }

        var chained = chain && castDefinition.Int("ChainSkillID") == skillId;
        var sameCast = cast.SkillId == skillId || chained;
        var newStep = step >= 2 && step <= SkillSteps.Count(definition) && !cast.Steps.Contains(step);
        var playing = now <= cast.StartedAt + SkillSteps.Animation(castDefinition) + CastSlack;

        return sameCast && newStep && playing;
    }

    private static int CoolTimeMs(CsvRow definition, int level, CharacterStats? stats)
    {
        var coolTime = (definition.Float("Cooltime") + definition.Float("LevelUpCooltime") * (level - 1)) * 1000f;

        if (stats is not null)
        {
            var reduction = Math.Clamp(stats.Get(StatusCoolTimeReduction), 0, MaxReductionRatio);
            coolTime = coolTime * (RatioBase - reduction) / 10000f;
        }

        return (int)Math.Max(0, coolTime);
    }
}
