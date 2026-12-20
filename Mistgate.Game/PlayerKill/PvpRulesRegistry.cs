using Mistgate.Game.World;
using Mistgate.GameData;

namespace Mistgate.Game.PlayerKill;

/// <summary>
/// Who may hit whom outside duels and battlefields, from PK_MODE, PK_GRADE and the STAGE PK columns:
/// <list type="bullet">
/// <item>party members are never attackable; the guild, allied guilds, friends and guilds on the attacker's non-target list
/// only in a mode that allows them;</item>
/// <item>a hostile guild, an aggressor, a chaotic player (a grade with a standing debuff) or a server visitor matched by the
/// mode's flags is fair game without consequence;</item>
/// <item>any other target the mode allows is an aggression on an innocent player (when the stage counts alignment); a
/// player under PK protection cannot be the target of one.</item>
/// </list>
/// Nobody is attackable, and no kill carries PK consequences, inside a safe area (<see cref="SafeAreaRegistry"/>).
/// </summary>
public sealed class PvpRulesRegistry(GameTables data, SafeAreaRegistry safeAreas)
{
    /// <summary>Grade of a player with no alignment history (the row holding 0 points; 2 when the table lacks one).</summary>
    public const int NeutralGrade = 2;

    private const int PeacefulMode = 1;

    private Dictionary<int, PkModeRule>? _modes;
    private List<PkGradeRule>? _grades;
    private Dictionary<int, PvpStageRule>? _stages;

    public IReadOnlyList<PkGradeRule> Grades => _grades ??= data.Table("PK_GRADE").Rows
        .Select(PkGradeRule.From)
        .OrderBy(grade => grade.Grade)
        .ToList();

    /// <summary>Lowest and highest alignment points a character can have.</summary>
    public int MinPoints => Grades.Count == 0 ? int.MinValue : Grades.Min(grade => grade.PointMin);

    public int MaxPoints => Grades.Count == 0 ? int.MaxValue : Grades.Max(grade => grade.PointMax);

    /// <summary>
    /// A monster kill moves alignment points only when the monster is at most this many levels below the killer
    /// (SYSTEM_DATA.PkMonsterKillLevelValue).
    /// </summary>
    public int MonsterKillLevelGap => data.Table("SYSTEM_DATA").Rows.FirstOrDefault()?.Int("PkMonsterKillLevelValue") ?? 0;

    public PkModeRule? Mode(int mode)
    {
        _modes ??= data.Table("PK_MODE").Rows.Select(PkModeRule.From).ToDictionary(rule => rule.Mode);

        return _modes.GetValueOrDefault(mode) ?? _modes.GetValueOrDefault(PeacefulMode);
    }

    public PvpStageRule Stage(int stageId)
    {
        _stages ??= data.Table("STAGE").Rows
            .GroupBy(row => row.Int("StageID"))
            .ToDictionary(group => group.Key, group => PvpStageRule.From(group.First()));

        return _stages.GetValueOrDefault(stageId) ?? PvpStageRule.None;
    }

    /// <summary>The player stands in a safe area of the stage.</summary>
    public bool InSafeArea(int stageId, PlayerEntity player) => safeAreas.Holds(stageId, player);

    public PkGradeRule? Grade(int grade) => Grades.FirstOrDefault(rule => rule.Grade == grade);

    /// <summary>The grade whose point range holds <paramref name="points"/>.</summary>
    public int GradeOf(int points) =>
        Grades.FirstOrDefault(grade => grade.Contains(points))?.Grade
        ?? (points < 0 ? Grades.LastOrDefault()?.Grade : Grades.FirstOrDefault()?.Grade)
        ?? NeutralGrade;

    /// <summary>A chaotic grade carries a standing debuff (PKGradeAttachBuffId).</summary>
    public bool IsChaotic(int grade) => Grade(grade) is { GradeBuffId: > 0 };

    public int ClampPoints(long points) => (int)Math.Clamp(points, MinPoints, MaxPoints);

    /// <summary>How a hit of an attacker in <paramref name="mode"/> on a target related by <paramref name="relation"/> counts.</summary>
    public PvpHitKind Decide(PkModeRule mode, PvpRelation relation, bool stageTendency)
    {
        if (Protects(mode, relation))
        {
            return PvpHitKind.Denied;
        }

        if (FairGame(mode, relation))
        {
            return PvpHitKind.Free;
        }

        var allowed = mode.AttackAnyone
                      || mode.AttacksGrade(relation.TargetGrade)
                      || (relation.SameGuild && mode.AttackGuild)
                      || (relation.AlliedGuild && mode.AttackAllyGuild)
                      || (relation.Friend && mode.AttackFriend);

        if (!allowed || relation.TargetProtected)
        {
            return PvpHitKind.Denied;
        }

        return stageTendency ? PvpHitKind.Aggression : PvpHitKind.Free;
    }

    /// <summary>Party, and guild / ally / friend / non-target guild ties the mode does not override.</summary>
    private static bool Protects(PkModeRule mode, PvpRelation relation) =>
        relation.SameParty
        || (relation.SameGuild && !mode.AttackGuild)
        || (relation.AlliedGuild && !mode.AttackAllyGuild)
        || (relation.Friend && !mode.AttackFriend)
        || (relation.ExceptedGuild && !mode.AttackExceptedGuild);

    /// <summary>Targets the mode may hit without it being an aggression.</summary>
    private bool FairGame(PkModeRule mode, PvpRelation relation) =>
        (relation.EnemyGuild && mode.AttackEnemyGuild)
        || (relation.TargetAggressor && mode.AttackAggressor)
        || (IsChaotic(relation.TargetGrade) && mode.AttacksGrade(relation.TargetGrade))
        || (relation.TargetVisitorSameWorld && mode.AttackVisitorSameWorld)
        || (relation.TargetVisitorOtherWorld && mode.AttackVisitorOtherWorld)
        || (relation.AttackerVisitor && relation.TargetNative && mode.AttackNative);
}
