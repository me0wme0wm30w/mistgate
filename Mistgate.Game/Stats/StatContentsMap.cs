using Mistgate.GameData;

namespace Mistgate.Game.Stats;

/// <summary>
/// STATUS_INFO: the stat-source ids the stat detail popup knows. stat_contents_id = a stat-source id from
/// STATUS_INFO.InfoValueAdd "(a,b)" (the client sums map[id] over a row's InfoValueAdd);
/// STATUS_INFO.ContentsId is a CONTENTS_OPEN id for the UI only and never goes on the wire.
/// </summary>
public static class StatContentsMap
{
    public static IReadOnlyList<int> SourceIds(GameTables data)
    {
        return data.Table("STATUS_INFO").Rows
            .SelectMany(row => SplitIdVector(row["InfoValueAdd"]))
            .Select(part => int.TryParse(part, out var id) ? id : 0)
            .Where(id => id > 0)
            .Distinct()
            .Order()
            .ToList();
    }

    private static string[] SplitIdVector(string vector)
    {
        return vector
            .Trim('(', ')', ' ')
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }
}
