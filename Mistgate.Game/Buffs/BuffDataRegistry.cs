using System.Globalization;
using Mistgate.GameData;

namespace Mistgate.Game.Buffs;

/// <summary>
/// Parsed buff tables: BUFF (<see cref="BuffDef"/>), BUFF_OVERLAPCALL (stack-threshold buffs), BUFF_PARTY (party size
/// bonuses) and the buff / crowd-control columns of SKILL_ATTACK (<see cref="SkillAttackEffect"/>). Built once on first use.
/// </summary>
public sealed class BuffDataRegistry(GameTables data)
{
    private const int EffectColumnCount = 3;
    private const int MaxBuffKind = 2;

    private Dictionary<int, BuffDef>? _defs;
    private ILookup<int, BuffOverlapCall>? _overlap;
    private Dictionary<int, SkillAttackEffect>? _attacks;

    public BuffDef? Def(int buffId)
    {
        _defs ??= data.Table("BUFF").Rows
            .Select(Parse)
            .Where(def => def.Id > 0)
            .GroupBy(def => def.Id)
            .ToDictionary(group => group.Key, group => group.First());

        return _defs.GetValueOrDefault(buffId);
    }

    public IEnumerable<BuffOverlapCall> OverlapCalls(int groupId)
    {
        _overlap ??= data.Table("BUFF_OVERLAPCALL").Rows
            .Select(ParseOverlapCall)
            .ToLookup(call => call.GroupId);

        return _overlap[groupId];
    }

    /// <summary>SKILL_ATTACK buffs / crowd control of an attack id (null when the attack is unknown).</summary>
    public SkillAttackEffect? Attack(int attackId)
    {
        _attacks ??= data.Table("SKILL_ATTACK").Rows
            .Select(ParseAttackEffect)
            .Where(attack => attack.AttackId > 0)
            .GroupBy(attack => attack.AttackId)
            .ToDictionary(group => group.Key, group => group.First());

        return _attacks.GetValueOrDefault(attackId);
    }

    /// <summary>BUFF_ATTACK row by BuffAttackID.</summary>
    public CsvRow? BuffAttack(int id) => id > 0 ? data.Table("BUFF_ATTACK").Find("BuffAttackID", id) : null;

    /// <summary>
    /// BUFF_PARTY.PartyProfitValue1 (1/10000 bonus) for a party of <paramref name="people"/> members in range.
    /// </summary>
    public int PartyBonus(int people)
    {
        return data.Table("BUFF_PARTY").Rows
            .Where(row => row.Int("ConditionPeople") <= people)
            .OrderByDescending(row => row.Int("ConditionPeople"))
            .Select(row => row.Int("PartyProfitValue1"))
            .FirstOrDefault();
    }

    /// <summary>BUFF_PARTY buffs (BuffId01/02) for a party size (none in the current data).</summary>
    public int[] PartyBuffs(int people)
    {
        return data.Table("BUFF_PARTY").Rows
            .Where(row => row.Int("ConditionPeople") == people)
            .SelectMany(row => new[] { row.Int("BuffId01"), row.Int("BuffId02") })
            .Where(buffId => buffId > 0)
            .ToArray();
    }

    /// <summary>"(a,b,c)" / "a" -> ints.</summary>
    public static int[] Ints(string text)
    {
        return text
            .Trim('(', ')', ' ')
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => int.TryParse(part.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
                ? value
                : 0)
            .ToArray();
    }

    private static BuffDef Parse(CsvRow row)
    {
        return new BuffDef(
            Id: row.Int("BuffId"),
            UseType: row.Int("BuffUseType"),
            ApplyType: row.Int("ApplyType"),
            OnSelf: row.Int("BuffTarget") == 1,
            UpdateRule: row.Int("UpdateRule"),
            KeepOnDie: row.Int("KeepType_Die") == 1,
            KeepOnStageOut: row.Int("KeepType_StageOut") == 1,
            KeepOnLogout: row.Int("KeepType_LogOut") == 1,
            ArmorType: row.Int("BuffArmorType"),
            Probability: row.Int("Buffprobability"),
            MaxStacks: row.Int("BuffOverlap"),
            OverlapCallGroup: row.Int("OverLapCallGroupID"),
            BuffAttackId: row.Int("BuffAttackID"),
            PlayTimeOnly: row.Int("TimeType") == 1,
            Kind: (BuffKind)Math.Clamp(row.Int("BuffType"), 0, MaxBuffKind),
            AlignToReset: row.Int("BuffTimeAlignType") == 1,
            Time: row.Float("BuffTime"),
            LevelUpTime: row.Float("LevelUpBuffTime"),
            Effects: ParseEffects(row),
            PassiveIds: PositiveInts(row["PassiveID"]),
            DetachIds: PositiveInts(row["detachBuffID"]),
            AppearBuff: row.Int("AppearBuff") == 1);
    }

    private static List<BuffEffect> ParseEffects(CsvRow row)
    {
        var effects = new List<BuffEffect>();

        for (var n = 1; n <= EffectColumnCount; n++)
        {
            var type = (BuffIndexType)row.Int($"BuffIndexType_{n}");
            if (type == BuffIndexType.None)
            {
                continue;
            }

            effects.Add(new BuffEffect(
                type,
                row.Int($"BuffIndex_{n}"),
                row.Long($"BuffValue_{n}"),
                row.Long($"LevelUpBuffValue_{n}"),
                row.Float($"BuffValueEx_{n}"),
                row.Int($"CalculateType_{n}")));
        }

        return effects;
    }

    private static BuffOverlapCall ParseOverlapCall(CsvRow row)
    {
        return new BuffOverlapCall(
            row.Int("OverLapCallID"),
            row.Int("OverLapCallGroupID"),
            row.Int("BuffOverlapLevel"),
            row.Int("BuffOverlapCntMin"),
            row.Int("BuffOverlapCntMax"),
            Ints(row["AttachBuffID"]),
            Ints(row["DetachBuffID"]));
    }

    private static SkillAttackEffect ParseAttackEffect(CsvRow row)
    {
        var moveRange = Math.Abs(row.Float("MoveRange"));
        var distance = Math.Max(row.Float("TargetDistanceMax"), row.Float("AttackDistanceMax"));

        return new SkillAttackEffect(
            row.Int("AttackId"),
            row.Int("SkillId"),
            PositiveInts(row["Buff"]),
            row.Int("CrowdControlType"),
            row.Float("CrowdControlTime"),
            Ints(row["CCBuff"]).FirstOrDefault())
        {
            AttackRagePoint = row.Int("AttackRagePoint"),
            HitRagePoint = row.Int("HitRagePoint"),
            MaxTargets = Math.Max(1, Math.Max(row.Int("TargetValue"), row.Int("PenetrateCount"))),
            Reach = Math.Max(0, distance) + moveRange,
            MoveRange = moveRange,
        };
    }

    private static int[] PositiveInts(string vector) => Ints(vector).Where(id => id > 0).ToArray();
}
