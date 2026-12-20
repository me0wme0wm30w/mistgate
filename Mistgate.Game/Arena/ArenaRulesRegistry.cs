using System.Collections.Concurrent;
using Mistgate.Game.Instances;
using Mistgate.GameData;

namespace Mistgate.Game.Arena;

/// <summary>
/// The Arena fields of BATTLE_FIELD_INFO (<see cref="ArenaField"/>): Bicheon Castle Arena and Demon Bull Temple Arena
/// (StageGroup), each as a Single Match and a Best of 3 (BattleFieldKind). Entry: EnterLevel, the Power Score
/// ConditionReqCombatPoint and NeedEnterCount Arena entries (NeedEnterType 3 = DUNGEON_TICKET NeedEnterTypeSub).
/// </summary>
public sealed class ArenaRulesRegistry(GameTables data)
{
    private const int WaitTimer = 0, FightTimer = 1, ClosingTimer = 3;

    private readonly ConcurrentDictionary<int, ArenaField?> _fields = new();

    /// <summary>The Arena field with this BattleFieldId (null = not an Arena field).</summary>
    public ArenaField? Find(int fieldId) => _fields.GetOrAdd(fieldId, Load);

    public bool IsField(int fieldId) => Find(fieldId) is not null;

    private ArenaField? Load(int fieldId)
    {
        if (data.Table(ContestInstanceDefs.ArenaTable).Find("BattleFieldId", fieldId) is not { } row)
        {
            return null;
        }

        var stageId = row.Int("StageId");
        var timers = ContestInstanceDefs.Timers(data, stageId);
        var round = timers[WaitTimer] + timers[FightTimer];
        var rounds = round > 0 ? Math.Max(1, (int)Math.Round((double)row.Int("BattleTime") / round)) : 1;
        var byTicket = row.Int("NeedEnterType") == InstanceDef.EnterByTicket;

        return new ArenaField(
            fieldId,
            stageId,
            row.Int("StageGroup"),
            rounds,
            row.Int("RecommendedPerson"),
            row.Long("ConditionReqCombatPoint"),
            row.Int("EnterLevel"),
            byTicket ? row.Long("NeedEnterTypeSub") : 0,
            byTicket ? Math.Max(1, row.Int("NeedEnterCount")) : 0,
            timers[WaitTimer],
            timers[FightTimer],
            timers[ClosingTimer],
            [row.Int("TeamLocation1"), row.Int("TeamLocation2")],
            [row.Int("StartTeamLocation1"), row.Int("StartTeamLocation2")]);
    }
}
