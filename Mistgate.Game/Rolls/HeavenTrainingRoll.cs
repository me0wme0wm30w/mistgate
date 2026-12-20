using Mistgate.GameData;

namespace Mistgate.Game.Rolls;

/// <summary>
/// The outcome roll of a heaven training level-up (rates per 10000): success climbs 1-3 levels, a critical fail drops
/// 0-3 levels, a plain fail changes nothing.
/// </summary>
internal static class HeavenTrainingRoll
{
    private const int RateBase = 10000;
    private const int MaxStep = 3;

    /// <summary>The level change of one attempt; <paramref name="criticalFail"/> tells whether a slump starts.</summary>
    public static int LevelChange(CsvRow levelRow, int level, int levelCap, out bool criticalFail)
    {
        criticalFail = false;

        var roll = Random.Shared.Next(RateBase);
        var successRate = levelRow.Int("HeavenTraining_Success");
        var failRate = levelRow.Int("HeavenTraining_Fail");

        if (roll < successRate)
        {
            var steps = PickStep(levelRow, "Success_Up{0}Level", zeroAllowed: false);

            return Math.Max(1, Math.Min(steps, levelCap - level));
        }

        if (roll >= successRate + failRate && levelRow.Int("HeavenTraining_CriticalFail") > 0)
        {
            criticalFail = true;

            return -Math.Min(level, PickStep(levelRow, "CriticalFail_Down{0}Level", zeroAllowed: true));
        }

        return 0;
    }

    /// <summary>Pick 1/2/3 by the three rate columns; 0 when <paramref name="zeroAllowed"/> and the roll misses them all.</summary>
    private static int PickStep(CsvRow row, string columnPattern, bool zeroAllowed)
    {
        var rates = Enumerable.Range(1, MaxStep)
            .Select(step => row.Int(string.Format(columnPattern, step)))
            .ToArray();

        var roll = Random.Shared.Next(RateBase);

        for (var i = 0; i < MaxStep; i++)
        {
            if (roll < rates[i])
            {
                return i + 1;
            }

            roll -= rates[i];
        }

        return zeroAllowed ? 0 : 1;
    }
}
