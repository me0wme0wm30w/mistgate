using Mistgate.Game.Rewards;
using Mistgate.Game.Rolls;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.Growth;

/// <summary>
/// Random option rolls for training / hole systems: a weighted pick from the option group chooses the option, its grade
/// rates choose a grade, and each grade has a few possible values. Options persist as text "index:value:slot:type;...".
/// </summary>
public sealed class RandomOptionService(GameTables data)
{
    private const int GradeCount = 10;
    private const int ValuesPerGrade = 5;

    public List<ItemOptionInfo> Roll(long groupId, int count, int minGrade = 1)
    {
        var pool = data.Table("ITEM_OPTION_RANDOM").Where("RandomOptionGroupId", groupId).ToList();
        var rolled = new List<ItemOptionInfo>();

        for (var slot = 1; slot <= Math.Max(0, count) && pool.Count > 0; slot++)
        {
            var picked = RewardService.Pick(pool, row => row.Long("OptionRate"));
            if (picked is null)
            {
                break;
            }

            var optionId = picked.Long("OptionTypeValue");
            var option = data.Table("ITEM_OPTION").Find("OptionId", optionId);
            var value = option is null ? 0u : RollValue(option, minGrade);

            rolled.Add(new ItemOptionInfo
            {
                Index = (uint)optionId,
                Value = value,
                Slot = (uint)slot,
                Type = (uint)picked.Int("AttributeType"),
            });
        }

        return rolled;
    }

    public static string Encode(IEnumerable<ItemOptionInfo> options) =>
        string.Join(';', options.Select(option => $"{option.Index}:{option.Value}:{option.Slot}:{option.Type}"));

    public static List<ItemOptionInfo> Decode(string data) =>
        data.Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(ParseOption)
            .ToList();

    /// <summary>Rolls a grade (never below <paramref name="minGrade"/>), then one of that grade's values.</summary>
    private static uint RollValue(CsvRow option, int minGrade)
    {
        var grades = Enumerable.Range(1, GradeCount)
            .Select(grade => (Grade: grade, Rate: grade < minGrade ? 0 : option.Long($"OptionGradeRate{grade:00}")))
            .ToList();

        var index = WeightedRoll.Index(grades, grade => grade.Rate, ZeroWeightFallback.None);
        var rolledGrade = Math.Max(1, index >= 0 ? grades[index].Grade : 0);

        var column = (rolledGrade - 1) * ValuesPerGrade + Random.Shared.Next(ValuesPerGrade) + 1;
        column = Math.Clamp(column, 1, GradeCount * ValuesPerGrade);

        return (uint)Math.Max(0, option.Long($"OptionGradeValue{column:00}"));
    }

    private static ItemOptionInfo ParseOption(string entry)
    {
        var fields = entry
            .Split(':')
            .Select(field => uint.TryParse(field, out var value) ? value : 0)
            .ToArray();

        return new ItemOptionInfo
        {
            Index = fields.ElementAtOrDefault(0),
            Value = fields.ElementAtOrDefault(1),
            Slot = fields.ElementAtOrDefault(2),
            Type = fields.ElementAtOrDefault(3),
        };
    }
}
