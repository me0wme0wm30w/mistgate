namespace Mistgate.Game.Achievements;

/// <summary>
/// One play-data counter (a PLAYDATA row): which events it counts and how. <see cref="Absolute"/> counters hold the
/// highest value reached (level, power, stage of a growth system) instead of a running total. A threshold counter
/// (<see cref="Threshold"/> above 0) holds 1 once the reached value is at least the threshold.
/// </summary>
public sealed record PlayDataDefinition(int Id, int Type, int Condition, long Value1, long Value2, bool Absolute)
{
    /// <summary>Highest-total counters whose first value is the total to reach rather than a key.</summary>
    private const int TotalGradeCondition = 55;

    public long Threshold => Condition == TotalGradeCondition ? Value1 : 0;

    public bool Matches(PlayDataEvent happened)
    {
        if (happened.Type != Type || happened.Condition != Condition)
        {
            return false;
        }

        var firstKeyMatches = Threshold > 0 || Value1 == 0 || Value1 == happened.Key1;
        var secondKeyMatches = Value2 == 0 || Value2 == happened.Key2;

        return firstKeyMatches && secondKeyMatches;
    }

    /// <summary>The amount this counter takes from an event of <paramref name="amount"/>.</summary>
    public long ValueOf(long amount)
    {
        if (Threshold > 0)
        {
            return amount >= Threshold ? 1 : 0;
        }

        return amount;
    }
}
