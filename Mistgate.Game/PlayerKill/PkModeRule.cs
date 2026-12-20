using Mistgate.GameData;

namespace Mistgate.Game.PlayerKill;

/// <summary>
/// One PK_MODE row: which players an attacker in this mode may hit. Peaceful (1) attacks only enemy guilds and server
/// visitors, Lawful (2) also aggressors and chaotic players (grade 3-5), Hostile (3) anyone but party, guild, allies and
/// friends, Carnage (4) anyone but the party. The visitor flags are target categories: a native of the zone's world, a
/// visitor from the attacker's own home world, a visitor from another world. Party members are never attackable.
/// </summary>
public sealed record PkModeRule(
    int Mode,
    bool AttackAnyone,
    bool AttackEnemyFaction,
    bool AttackGuild,
    bool AttackAllyGuild,
    bool AttackEnemyGuild,
    bool AttackFriend,
    bool AttackExceptedGuild,
    bool AttackNative,
    bool AttackVisitorSameWorld,
    bool AttackVisitorOtherWorld,
    bool AttackAggressor,
    IReadOnlyList<bool> AttackGrades)
{
    public const int GradeCount = 5;

    /// <summary>Whether players of PK grade <paramref name="grade"/> (1..5) are fair game in this mode.</summary>
    public bool AttacksGrade(int grade) => grade >= 1 && grade <= AttackGrades.Count && AttackGrades[grade - 1];

    public static PkModeRule From(CsvRow row)
    {
        var grades = Enumerable.Range(1, GradeCount)
            .Select(grade => row.Int($"AttackGradeType{grade:00}") > 0)
            .ToList();

        return new PkModeRule(
            row.Int("PkMode"),
            row.Int("AttackPvP") > 0,
            row.Int("AttackEnemyFaction") > 0,
            row.Int("AttackGuild") > 0,
            row.Int("AttackAllyGuild") > 0,
            row.Int("AttackEnemyGuild") > 0,
            row.Int("AttackFriend") > 0,
            row.Int("AttackExceptingGuild") > 0,
            row.Int("AttackNotServerVister") > 0,
            row.Int("AttackServerVisterSame") > 0,
            row.Int("AttackServerVisterNotSame") > 0,
            row.Int("AttackPink") > 0,
            grades);
    }
}
