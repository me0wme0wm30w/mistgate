using System.Globalization;

namespace Mistgate.GameData;

/// <summary>One data row of a <see cref="CsvTable"/>; missing columns and unparsable numbers read as "" / 0.</summary>
public sealed class CsvRow(IReadOnlyList<string> values, IReadOnlyDictionary<string, int> index)
{
    public string this[string column]
    {
        get
        {
            return index.TryGetValue(column, out var position) && position < values.Count
                ? values[position]
                : "";
        }
    }

    public int Int(string column)
    {
        return int.TryParse(this[column], NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : 0;
    }

    public long Long(string column)
    {
        return long.TryParse(this[column], NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : 0;
    }

    public float Float(string column)
    {
        return float.TryParse(this[column], NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0;
    }

    /// <summary>"(x,y,z)" -> [x, y, z]</summary>
    public float[] Vector(string column)
    {
        var parts = this[column].Trim('(', ')', ' ').Split(',', StringSplitOptions.RemoveEmptyEntries);

        return parts.Select(ParseFloatOrZero).ToArray();
    }

    private static float ParseFloatOrZero(string text)
    {
        return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0;
    }
}
