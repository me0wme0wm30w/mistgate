using Mistgate.Game.Instances;
using Mistgate.Game.Rewards;
using Mistgate.Game.Warp;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.MagicSquare;

/// <summary>
/// CLIENT_GAME_LEAVE_MAGIC_SQUARE (no reply) -> ends the stay (counts a clear) and warps back to the stage return
/// point.
/// </summary>
[Packet(PacketType.ClientGameLeaveMagicSquare)]
public sealed class LeaveMagicSquareHandler(
    DungeonService dungeons,
    WarpService warps,
    RewardService rewards,
    GameTables data) : PacketHandler<CLIENT_GAME_LEAVE_MAGIC_SQUARE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_LEAVE_MAGIC_SQUARE req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var (squareId, stage) = await dungeons.LeaveAsync(characterId, DungeonService.MagicSquare);
        if (stage == 0 && data.Table("MAGICSQUARE").Find("MagicSquareId", squareId) is { } row)
        {
            stage = row.Int("StageId");
        }

        if (squareId == 0)
        {
            ctx.Log.LogDebug("leave MagicSquare: not inside");
            return;
        }

        var returnPoint = warps.Return(stage, await rewards.ClassIdAsync(characterId));
        var warpResult = await warps.WarpAsync(ctx, returnPoint);
        if (warpResult != 0)
        {
            ctx.Log.LogWarning("leave MagicSquare {Dungeon}: warp failed {Result}", squareId, warpResult);
        }
    }
}
