namespace Mistgate.Game.Achievements;

/// <summary>
/// Something a player did that play-data counters (PLAYDATA) may count: the counter kind (PlayDataType), the condition
/// (ConditionType) and up to two condition keys. A counter whose ConditionTypeValue1 / ConditionTypeValue2 is 0 counts the
/// event whatever that key is. <see cref="CounterId"/> above 0 counts that one counter directly instead (counters the
/// fame quests use that the play-data table does not list).
/// </summary>
public readonly record struct PlayDataEvent(int Type, int Condition, long Key1 = 0, long Key2 = 0, int CounterId = 0)
{
    /// <summary>Counts the counter <paramref name="playDataId"/> itself.</summary>
    public static PlayDataEvent Counter(int playDataId) => new(0, 0, CounterId: playDataId);
}
