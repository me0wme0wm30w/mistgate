using System.Collections.Concurrent;
using System.Globalization;
using nietras.SeparatedValues;

namespace Mistgate.GameData;

/// <summary>
/// Reader for the client's data tables (CSV, quoted fields, header row) in GameData/tables, provided by the operator
/// (see Mistgate.Server/GameData/README.md).
/// </summary>
public sealed class CsvTable
{
    /// <summary>
    /// RFC 4180 reading: always comma-separated (no separator detection), quotes unescaped, rows of any width.
    /// The header is read as a plain row so duplicate column names keep the first one; repeated cell values share one
    /// string per column, which keeps the ~1.5M loaded rows small.
    /// </summary>
    private static readonly SepReaderOptions Options = Sep.New(',').Reader(options => options with
    {
        HasHeader = false,
        Unescape = true,
        DisableColCountCheck = true,
        CreateToString = SepToString.PoolPerCol(),
    });

    private readonly ConcurrentDictionary<string, Dictionary<string, CsvRow>> _indexes =
        new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<string> Columns { get; }

    public IReadOnlyList<CsvRow> Rows { get; }

    private CsvTable(IReadOnlyList<string> columns, IReadOnlyList<CsvRow> rows)
    {
        Columns = columns;
        Rows = rows;
    }

    /// <summary>
    /// First row whose <paramref name="column"/> equals <paramref name="key"/> (indexed on first use).
    /// </summary>
    public CsvRow? Find(string column, long key) => Find(column, key.ToString(CultureInfo.InvariantCulture));

    public CsvRow? Find(string column, string key)
    {
        var rowsByKey = _indexes.GetOrAdd(column, BuildIndex);

        return rowsByKey.GetValueOrDefault(key);
    }

    /// <summary>All rows whose <paramref name="column"/> equals <paramref name="key"/>.</summary>
    public IEnumerable<CsvRow> Where(string column, long key)
    {
        var text = key.ToString(CultureInfo.InvariantCulture);

        return Rows.Where(row => row[column] == text);
    }

    public static CsvTable Empty { get; } = new([], []);

    /// <summary>
    /// The table in <paramref name="path"/> (UTF-8, BOM optional). Rows with a single field (blank lines) are skipped.
    /// </summary>
    public static CsvTable Load(string path)
    {
        using var reader = Options.FromFile(path);
        string[]? columns = null;
        Dictionary<string, int>? index = null;
        var rows = new List<CsvRow>();

        foreach (var row in reader)
        {
            if (columns is null)
            {
                columns = Values(row);
                index = IndexOf(columns);
            }
            else if (row.ColCount > 1)
            {
                rows.Add(new CsvRow(Values(row), index!));
            }
        }

        return columns is null ? new CsvTable([], []) : new CsvTable(columns, rows);
    }

    /// <summary>First row per distinct value of <paramref name="column"/>.</summary>
    private Dictionary<string, CsvRow> BuildIndex(string column)
    {
        return Rows
            .GroupBy(row => row[column])
            .ToDictionary(group => group.Key, group => group.First());
    }

    private static string[] Values(SepReader.Row row)
    {
        var values = new string[row.ColCount];
        for (var i = 0; i < values.Length; i++)
        {
            values[i] = row[i].ToString();
        }

        return values;
    }

    /// <summary>Column name -> position, case-insensitive; a repeated name maps to its first position.</summary>
    private static Dictionary<string, int> IndexOf(string[] columns)
    {
        var index = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < columns.Length; i++)
        {
            index.TryAdd(columns[i], i);
        }

        return index;
    }
}
