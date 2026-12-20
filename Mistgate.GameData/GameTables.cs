using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace Mistgate.GameData;

/// <summary>
/// Read-only game tables, loaded from the operator-provided GameData/tables folder (revision in tables/REVISION).
/// Only what the server currently uses is projected into typed records; add projections as systems are implemented.
/// </summary>
public sealed class GameTables
{
    private const int StartingSkillColumns = 7;
    private const int QuickSlotColumns = 2;

    private readonly ConcurrentDictionary<string, CsvTable> _tables = new(StringComparer.OrdinalIgnoreCase);

    public string TablesDir { get; }

    public IReadOnlyDictionary<int, ClassCreate> ClassCreate { get; }

    public IReadOnlyDictionary<int, StageRow> Stages { get; }

    public ClassCreate DefaultStart { get; }

    /// <summary>
    /// Data requests the client issues while entering the world (answered on the sequential data packet).
    /// </summary>
    public IReadOnlyList<ushort> LoginSequence { get; }

    public GameTables(ILogger<GameTables> log)
        : this(log, Path.Combine(AppContext.BaseDirectory, "GameData"))
    {
    }

    /// <summary>
    /// Game data from an explicit GameData folder (holding tables/ and login_sequence.json), e.g. the source tree in
    /// tests.
    /// </summary>
    public GameTables(ILogger<GameTables> log, string directory)
    {
        TablesDir = Path.Combine(directory, "tables");

        ClassCreate = Table("CLASS_CREATE").Rows
            .Select(ReadClassCreate)
            .ToDictionary(start => start.ClassId);

        Stages = Table("STAGE").Rows
            .Select(row => new StageRow(row.Int("StageID"), row["StageType"], row["GraphicLevel"], row.Int("ChannelId")))
            .GroupBy(stage => stage.StageID)
            .ToDictionary(group => group.Key, group => group.First());

        DefaultStart = ClassCreate.Values.OrderBy(start => start.ClassId).First();
        LoginSequence = ReadLoginSequence(Path.Combine(directory, "login_sequence.json"));

        log.LogInformation("game data: {Classes} classes, {Stages} stages, {Login} login requests (tables: {Dir})",
            ClassCreate.Count, Stages.Count, LoginSequence.Count, TablesDir);
    }

    /// <summary>A data table by name, parsed once and cached. Missing tables are empty.</summary>
    public CsvTable Table(string name)
    {
        return _tables.GetOrAdd(name, tableName =>
        {
            var path = Path.Combine(TablesDir, tableName + ".csv");

            return File.Exists(path) ? CsvTable.Load(path) : CsvTable.Empty;
        });
    }

    public ClassCreate StartFor(int classId)
    {
        return ClassCreate.GetValueOrDefault(classId) ?? DefaultStart with { ClassId = classId };
    }

    private static ClassCreate ReadClassCreate(CsvRow row)
    {
        int[] startingItems =
        [
            row.Int("InitWeapon"),
            row.Int("InitArmor_Top"),
            row.Int("InitArmor_Pants"),
        ];

        var startingSkills = Enumerable.Range(1, StartingSkillColumns)
            .Select(slot => row.Int($"InitSkill0{slot}"))
            .Where(skillId => skillId > 0)
            .ToArray();

        var quickSlotItems = Enumerable.Range(1, QuickSlotColumns)
            .Select(slot => new QuickSlotGrant(
                row.Int($"QuickSlotAuto{slot}"),
                row.Int($"QuickSlot{slot}_Item"),
                row.Int($"QuickSlot{slot}_ItemCount")))
            .Where(grant => grant.ItemId > 0 && grant.Count > 0)
            .ToArray();

        return new ClassCreate(
            row.Int("ClassId"),
            row.Int("InitStageId"),
            row.Vector("InitPosition"),
            startingItems.Where(itemId => itemId > 0).ToArray(),
            row.Int("InitCostume"),
            startingSkills,
            row.Int("QuestStartId"),
            quickSlotItems);
    }

    private static List<ushort> ReadLoginSequence(string path)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(path));

        return document.RootElement
            .GetProperty("requests")
            .EnumerateArray()
            .Select(request => (ushort)request.GetInt32())
            .ToList();
    }
}
