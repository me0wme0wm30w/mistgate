using Mistgate.Domain.Content;
using Mistgate.Game.Achievements;
using Mistgate.Game.Characters;
using Mistgate.Game.Rewards;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.Growth;

/// <summary>
/// Holy puzzle (HOLY_PUZZLE / HOLY_PUZZLE_PIECE). Restoring a piece needs its lower pieces restored, pays the piece's
/// costs and succeeds with its success rate. Enough restored pieces of a grade activate the puzzle passive. Restored
/// pieces persist (kind holypuzzle). Each restored piece counts on the Divine Chart restore play-data counter of its
/// piece group.
/// </summary>
public sealed class HolyPuzzleService(
    GameTables data,
    RewardService rewards,
    ContentProgressService progress,
    PlayDataService playData)
{
    private const string PieceTable = "HOLY_PUZZLE_PIECE";
    private const string PuzzleTable = "HOLY_PUZZLE";
    private const int SuccessRateScale = 100000;
    private const int MaterialSlots = 4;

    public async Task<HashSet<long>> RestoredAsync(long characterId)
    {
        var pieces = await progress.ListAsync(characterId, ContentKinds.HolyPuzzle);

        return pieces
            .Where(piece => piece.Value > 0)
            .Select(piece => piece.Key)
            .ToHashSet();
    }

    public async Task<(int Result, bool Success, int Passive, int SubPassive, RewardBag Bag)> RestoreAsync(
        long characterId,
        int pieceId)
    {
        var bag = new RewardBag();

        var piece = data.Table(PieceTable).Find("PieceId", pieceId);
        if (piece is null)
        {
            return ((int)PacketError.ItemNotExistItem, false, 0, 0, bag);
        }

        var restored = await RestoredAsync(characterId);
        if (restored.Contains(pieceId))
        {
            return ((int)PacketError.HolypuzzleAlreadyExistPiece, false, 0, 0, bag);
        }

        var lowerPieces = RewardService.Longs(piece, "UnityPieceId").Where(id => id > 0);
        if (!lowerPieces.All(restored.Contains))
        {
            return ((int)PacketError.HolypuzzleNotEnoughLowPiece, false, 0, 0, bag);
        }

        var costError = await SpendCostsAsync(characterId, piece, bag);
        if (costError != 0)
        {
            return (costError, false, 0, 0, bag);
        }

        var success = Random.Shared.Next(SuccessRateScale) < Math.Max(1, piece.Int("SuccessRate"));
        var (passive, subPassive) = (0, 0);

        if (success)
        {
            await MarkRestoredAsync(characterId, pieceId);
            restored.Add(pieceId);
            (passive, subPassive) = ActivePassive(piece.Int("PuzzleId"), restored);
            await playData.TrackAsync(null, characterId, PlayDataEvents.DivineChartRestored(piece.Int("PlayDataGroup")));
        }

        await rewards.SaveAsync();

        return (0, success, passive, subPassive, bag);
    }

    /// <summary>Pays the main cost and then each material; returns 0 or the error of the first one missing.</summary>
    private async Task<int> SpendCostsAsync(long characterId, CsvRow piece, RewardBag bag)
    {
        if (!await rewards.SpendAsync(characterId, piece.Long("NeedCostId"), piece.Long("NeedCostCount"), bag))
        {
            return (int)PacketError.HolypuzzleNotEnoughCost;
        }

        for (var n = 1; n <= MaterialSlots; n++)
        {
            var materialId = piece.Long($"NeedUse0{n}Id");
            var materialCount = piece.Long($"NeedItem0{n}Count");

            if (!await rewards.SpendAsync(characterId, materialId, materialCount, bag))
            {
                return (int)PacketError.HolypuzzleNotEnoughMeterial;
            }
        }

        return 0;
    }

    private async Task MarkRestoredAsync(long characterId, int pieceId)
    {
        var pieceProgress = await progress.GetAsync(characterId, ContentKinds.HolyPuzzle, pieceId);
        pieceProgress.Value = 1;
        pieceProgress.Time = UnixTime.Now;
        ContentProgressService.Touch(pieceProgress);
    }

    /// <summary>The passive of the highest puzzle grade whose piece requirement is met, or (0, 0).</summary>
    private (int Passive, int SubPassive) ActivePassive(int puzzleId, HashSet<long> restored)
    {
        var puzzlePieces = data.Table(PieceTable).Where("PuzzleId", puzzleId).ToList();
        var grades = data.Table(PuzzleTable)
            .Where("PuzzleId", puzzleId)
            .OrderByDescending(grade => grade.Int("PuzzleGrade"));

        foreach (var grade in grades)
        {
            var requiredGrade = grade.Int("PassiveOpenPieceGrade");
            var restoredOfGrade = puzzlePieces.Count(candidate =>
                candidate.Int("PieceGrade") == requiredGrade && restored.Contains(candidate.Int("PieceId")));

            if (restoredOfGrade >= grade.Int("PassiveOpenPieceCount"))
            {
                return (grade.Int("PassiveId"), grade.Int("PassiveId_Sub"));
            }
        }

        return (0, 0);
    }
}
