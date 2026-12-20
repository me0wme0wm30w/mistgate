using Mistgate.Game.Growth;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.HolyPuzzle;

/// <summary>
/// CLIENT_GAME_HOLY_PUZZLE_RESTORE {RestorePuzzlePieceId} -> pays HOLY_PUZZLE_PIECE cost, rolls SuccessRate, activates
/// puzzle passives -> GAME_CLIENT_HOLY_PUZZLE_RESTORE.
/// </summary>
[Packet(PacketType.ClientGameHolyPuzzleRestore)]
public sealed class HolyPuzzleRestoreHandler(HolyPuzzleService puzzle, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_HOLY_PUZZLE_RESTORE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_HOLY_PUZZLE_RESTORE req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var (result, success, passiveId, subPassiveId, bag) =
            await puzzle.RestoreAsync(characterId, req.RestorePuzzlePieceId);

        var reply = new GAME_CLIENT_HOLY_PUZZLE_RESTORE
        {
            Result = result,
            IsSuccess = success,
            RestorePuzzlePieceId = req.RestorePuzzlePieceId,
            ActivePassiveId = passiveId,
            ActiveSubPassiveId = subPassiveId,
        };
        reply.CostInfo.AddRange(bag.CostInfos);
        reply.UpdateItems.AddRange(bag.StackViews);
        await ctx.SendAsync(PacketType.GameClientHolyPuzzleRestore, reply);

        if (ctx.Session.CharacterId is { } currentCharacterId)
        {
            await stats.PushAsync(ctx, currentCharacterId);
        }
    }
}
