using Mistgate.Domain.Characters;
using Mistgate.Domain.Content;
using Mistgate.Game.Growth;
using Mistgate.GameData;

namespace Mistgate.Game.Stats;

/// <summary>
/// Content-progress part of <see cref="CharacterStatSources"/>: scripture hall, heaven training, closed training, holy
/// puzzle and divine dragon.
/// </summary>
internal sealed class CharacterContentStats(StatTableRegistry tables)
{
    private const int ClosedTrainingCollectAttributeCount = 8;

    /// <summary>Heaven node keys pack the training group and node group: group * 1000 + node group.</summary>
    private const int HeavenNodeKeyFactor = 1000;

    public void Collect(Character character, List<ContentProgress> content, StatAccumulator accumulator)
    {
        int closedTrainingTotal = 0;

        foreach (var progress in content)
        {
            accumulator.Source = ContentSource(progress.Kind);

            switch (progress.Kind)
            {
                case ContentKinds.Scripturehall when progress.Value > 0:
                    AddScriptureHall(character, progress, accumulator);
                    break;

                case ContentKinds.HeavenNode when progress.Value2 > 0:
                    AddHeavenNode(character, progress, accumulator);
                    break;

                case ContentKinds.HeavenGrade:
                case ContentKinds.DivineDragon:
                    foreach (var option in RandomOptionService.Decode(progress.Data))
                    {
                        accumulator.Add((int)option.Type, option.Value);
                    }

                    break;

                case ContentKinds.ClosedTraining when progress.Value > 0:
                    closedTrainingTotal += (int)progress.Value;
                    AddClosedTraining(progress, accumulator);
                    break;

                case ContentKinds.HolyPuzzle when progress.Value > 0:
                    if (tables.First("HOLY_PUZZLE_PIECE", ("PieceId", progress.Key)) is { } piece)
                    {
                        accumulator.Add(piece.Int("Status_Id"), piece.Long("Status_Value"));
                    }

                    break;
            }
        }

        accumulator.Source = StatSourceId.SolitudeTraining;
        if (closedTrainingTotal > 0)
        {
            AddClosedTrainingCollection(closedTrainingTotal, accumulator);
        }

        accumulator.Source = StatSourceId.DivineChart;
        AddHolyPuzzlePassives(content, accumulator);
    }

    private static int ContentSource(string kind) => kind switch
    {
        ContentKinds.Scripturehall => StatSourceId.ScriptureHall,
        ContentKinds.HeavenNode or ContentKinds.HeavenGrade => StatSourceId.CosmicHarmony,
        ContentKinds.DivineDragon => StatSourceId.DivineDragonDescent,
        ContentKinds.ClosedTraining => StatSourceId.SolitudeTraining,
        ContentKinds.HolyPuzzle => StatSourceId.DivineChart,
        _ => 0,
    };

    private void AddScriptureHall(Character character, ContentProgress progress, StatAccumulator accumulator)
    {
        var rows = tables
            .Match("SCRIPTUREHALL_COLLECTION", ("PhaseGroupId", progress.Key))
            .Where(row => row.Int("ClassId") == character.ClassId || row.Int("ClassId") == 0);

        foreach (var row in rows)
        {
            accumulator.Add(row.Int("StatusId"), row.Long("StatusValue"));
        }
    }

    private void AddHeavenNode(Character character, ContentProgress progress, StatAccumulator accumulator)
    {
        var level = tables.First(
            "HEAVEN_TRAINING_LEVEL",
            ("HeavenTrainingGroupId", progress.Key / HeavenNodeKeyFactor),
            ("ClassId", character.ClassId),
            ("HeavenTraining_NodeGroup", progress.Key % HeavenNodeKeyFactor),
            ("HeavenTraining_Level", progress.Value2));

        if (level is not null)
        {
            accumulator.Add(level.Int("Status_Id"), level.Long("Status_Value"));
        }
    }

    private void AddClosedTraining(ContentProgress progress, StatAccumulator accumulator)
    {
        var level = tables.First(
            "CLOSED_TRAINING_LEVEL",
            ("TrainingStatusId", progress.Key),
            ("TrainingLevel", progress.Value));

        if (level is not null)
        {
            accumulator.Add(level.Int("AttributeType"), level.Long("AttributeValue"));
        }
    }

    private void AddClosedTrainingCollection(int totalLevel, StatAccumulator accumulator)
    {
        var step = tables.Table("CLOSED_TRAINING_COLLECT").Rows
            .Where(row => row.Int("TrainingTotalLevel") <= totalLevel)
            .OrderByDescending(row => row.Int("CollectStep"))
            .FirstOrDefault();

        accumulator.Add(StatTableRegistry.Pairs(
            step,
            "AttributeType{0:00}",
            "AttributeValue{0:00}",
            ClosedTrainingCollectAttributeCount));
    }

    /// <summary>Holy puzzle passive: enough restored pieces of the required grade.</summary>
    private void AddHolyPuzzlePassives(List<ContentProgress> content, StatAccumulator accumulator)
    {
        var restoredPieces = content
            .Where(progress => progress.Kind == ContentKinds.HolyPuzzle && progress.Value > 0)
            .Select(progress => tables.First("HOLY_PUZZLE_PIECE", ("PieceId", progress.Key)))
            .OfType<CsvRow>()
            .ToList();

        foreach (var puzzlePieces in restoredPieces.GroupBy(piece => piece.Int("PuzzleId")))
        {
            foreach (var puzzle in tables.Match("HOLY_PUZZLE", ("PuzzleId", puzzlePieces.Key)))
            {
                if (!PassiveOpened(puzzle, puzzlePieces))
                {
                    continue;
                }

                accumulator.AddPassive(puzzle.Int("PassiveId"), 1);
                accumulator.AddPassive(puzzle.Int("PassiveId_Sub"), 1);
                accumulator.BonusCombatPoint += puzzle.Long("BattlePoint");
            }
        }
    }

    private static bool PassiveOpened(CsvRow puzzle, IEnumerable<CsvRow> restoredPieces)
    {
        int requiredCount = puzzle.Int("PassiveOpenPieceCount");
        if (requiredCount <= 0)
        {
            return false;
        }

        int requiredGrade = puzzle.Int("PassiveOpenPieceGrade");

        return restoredPieces.Count(piece => piece.Int("PieceGrade") >= requiredGrade) >= requiredCount;
    }
}
