using nietras.SeparatedValues;

namespace Mistgate.Updater.Tables;

/// <summary>
/// Reads one of the client's csv tables (header row, quoted fields) as column -> value per row, with the same reader options as the
/// server's own table loading. Only the few columns the updater needs are read this way.
/// </summary>
public static class CsvRecords
{
    private static readonly SepReaderOptions Options = Sep.New(',').Reader(o => o with
    {
        HasHeader = false,
        Unescape = true,
        DisableColCountCheck = true,
    });

    public static IReadOnlyList<IReadOnlyDictionary<string, string>> Read(string path)
    {
        using var reader = Options.FromFile(path);

        string[]? header = null;
        var records = new List<IReadOnlyDictionary<string, string>>();

        foreach (var row in reader)
        {
            if (header is null)
            {
                header = new string[row.ColCount];
                for (var i = 0; i < header.Length; i++)
                {
                    header[i] = row[i].ToString();
                }

                continue;
            }

            var record = new Dictionary<string, string>(StringComparer.Ordinal);
            for (var i = 0; i < header.Length; i++)
            {
                record[header[i]] = i < row.ColCount ? row[i].ToString() : "";
            }

            records.Add(record);
        }

        return records;
    }
}
