using Mistgate.GameData;

namespace Mistgate.Game.DeadValley;

/// <summary>
/// Dead Valley rules from the tables: DEAD_VALLEY_INFO (stage, teams, reward floor, MVP rule) and the point rules of
/// DEAD_VALLEY_SCORE rows of the info's Score_GroupId on its stage, by EventType:
///  - 1 a player kill; a row of 100 + the victim's class gives the points for a victim of that class instead;
///  - 2 a monster kill (MonsterId): bosses, Cintamani Stones;
///  - 3 a stat bead absorbed (AbilityOrbId = the bead's OBJECT id);
///  - 4 another player revived.
/// Fighters use the per-class values of DEAD_VALLEY_CHARACTER (the rows of DEAD_VALLEY_SETTING.CharacterStat_GroupId of
/// the info's Dead_Valley_SettingId) while in the valley.
/// </summary>
public sealed class DeadValleyRulesRegistry(GameTables data)
{
    private const int PlayerKillEvent = 1, MonsterKillEvent = 2, BeadEvent = 3, RevivalEvent = 4;
    private const int ClassKillEventBase = 100;
    private const int DefaultTeamCount = 10;
    private const int PresetSkillSlots = 13;

    public CsvRow? Info => data.Table("DEAD_VALLEY_INFO").Rows.FirstOrDefault();

    public int StageId => Info?.Int("StageId") ?? 0;

    /// <summary>Teams of a battle (EnterIngameTeam_Value).</summary>
    public int TeamCount => Math.Max(1, Info?.Int("EnterIngameTeam_Value") ?? DefaultTeamCount);

    /// <summary>Battle score below which a battle earns no rewards (Reward_MinScore).</summary>
    public int RewardMinScore => Info?.Int("Reward_MinScore") ?? 0;

    /// <summary>The MVP is picked among the teams ranked this high or better (MVP_TeamRankingLimit).</summary>
    public int MvpTeamRankLimit => Math.Max(1, Info?.Int("MVP_TeamRankingLimit") ?? 1);

    public int RewardGroupId => Info?.Int("Reward_GroupId") ?? 0;

    /// <summary>The DEAD_VALLEY_SETTING row of the info (Dead_Valley_SettingId): stat bead loss and drop rules.</summary>
    public CsvRow? Setting => data.Table("DEAD_VALLEY_SETTING").Find("SettingId", Info?.Int("Dead_Valley_SettingId") ?? 0);

    public bool IsValley(int stageId) => stageId != 0 && stageId == StageId;

    /// <summary>OBJECT ids of the stat beads (the AbilityOrbId of the EventType 3 rows).</summary>
    public IEnumerable<int> BeadObjectIds() =>
        Rows().Where(row => row.Int("EventType") == BeadEvent).Select(row => row.Int("AbilityOrbId")).Where(id => id > 0);

    /// <summary>DEAD_VALLEY_CHARACTER row of a class in the valley's character group; null when the tables have none.</summary>
    public CsvRow? CharacterRow(int classId)
    {
        var setting = data.Table("DEAD_VALLEY_SETTING").Find("SettingId", Info?.Int("Dead_Valley_SettingId") ?? 0);
        if (setting is null)
        {
            return null;
        }

        var groupId = setting.Int("CharacterStat_GroupId");

        return data.Table("DEAD_VALLEY_CHARACTER")
            .Where("GroupId", groupId)
            .FirstOrDefault(row => row.Int("ClassId") == classId);
    }

    /// <summary>
    /// Level of a preset skill of the class in the valley (PlayerSkill01..13 with PlayerSkillNN_Level): fighters cast these
    /// whether they learned them or not. 0 when the skill is not one of the class's presets.
    /// </summary>
    public int PresetSkillLevel(int classId, int skillId)
    {
        if (skillId <= 0 || CharacterRow(classId) is not { } row)
        {
            return 0;
        }

        return Enumerable.Range(1, PresetSkillSlots)
            .Where(slot => row.Int($"PlayerSkill{slot:00}") == skillId)
            .Select(slot => Math.Max(1, row.Int($"PlayerSkill{slot:00}_Level")))
            .FirstOrDefault();
    }

    public int PlayerKill(int victimClassId) =>
        Points(ClassKillEventBase + victimClassId) ?? Points(PlayerKillEvent) ?? 0;

    public int MonsterKill(int monsterId) => Points(MonsterKillEvent, row => row.Long("MonsterId") == monsterId) ?? 0;

    /// <summary>The monster has a kill rule in the valley (a valley monster rather than a look-alike).</summary>
    public bool ScoresMonster(int monsterId) =>
        Rows().Any(row => row.Int("EventType") == MonsterKillEvent && row.Long("MonsterId") == monsterId);

    public int Bead(long objectId) => Points(BeadEvent, row => row.Long("AbilityOrbId") == objectId) ?? 0;

    public int Revival() => Points(RevivalEvent) ?? 0;

    private int? Points(int eventType, Func<CsvRow, bool>? match = null)
    {
        var row = Rows().FirstOrDefault(row => row.Int("EventType") == eventType && (match is null || match(row)));

        return row?.Int("ScoreValue");
    }

    private IEnumerable<CsvRow> Rows()
    {
        if (Info is not { } info)
        {
            return [];
        }

        var stageId = info.Int("StageId");

        return data.Table("DEAD_VALLEY_SCORE")
            .Where("GroupId", info.Int("Score_GroupId"))
            .Where(row => row.Int("StageId") == stageId);
    }
}
