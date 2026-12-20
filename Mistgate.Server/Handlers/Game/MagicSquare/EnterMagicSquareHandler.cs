using Mistgate.Game;
using Mistgate.Game.Instances;
using Mistgate.Game.Rewards;
using Mistgate.Game.Warp;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.MagicSquare;

/// <summary>
/// CLIENT_GAME_ENTER_MAGIC_SQUARE {MagicSquareId} (no own reply) -> level/ticket checks (MAGICSQUARE), records the
/// stay, warps to StartStageId, pushes GAME_CLIENT_MAGIC_SQUARE_TIME.
/// </summary>
[Packet(PacketType.ClientGameEnterMagicSquare)]
public sealed class EnterMagicSquareHandler(DungeonService dungeons, WarpService warps, GameTables data)
    : PacketHandler<CLIENT_GAME_ENTER_MAGIC_SQUARE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_ENTER_MAGIC_SQUARE req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var row = data.Table("MAGICSQUARE").Find("MagicSquareId", req.MagicSquareId);
        if (row is null)
        {
            await SendFailAsync(ctx, (uint)PacketError.MagicSquareWrongStage);
            return;
        }

        var stage = row.Int("StartStageId");
        var (result, bag, stay) = await dungeons.EnterAsync(
            characterId,
            DungeonService.MagicSquare,
            req.MagicSquareId,
            stage,
            row.Int("NeedEnterType"),
            row.Long("NeedEnterTypeSub"),
            row.Int("NeedEnterCount"),
            row.Long("NeedUseItem"),
            row.Int("NeedItemCount"),
            row.Int("NeedLevel"),
            row.Int("MDgnTimer"));
        await RewardPush.SendAsync(ctx, bag);

        if (result != 0 || stay is null)
        {
            await SendFailAsync(ctx, (uint)result);
            return;
        }

        var stageRow = data.Table("MAGICSQUARESTAGE").Find("StageId", stage);
        var location = stageRow is null ? 0 : (int)RewardService.Longs(stageRow, "PositionLocation").FirstOrDefault();
        var target = warps.Location(location) ?? warps.StartOf(stage);
        if (target is not null)
        {
            await warps.WarpAsync(ctx, target);
        }

        await ctx.SendAsync(PacketType.GameClientMagicSquareTime, new GAME_CLIENT_MAGIC_SQUARE_TIME
        {
            ExitTime = (ulong)stay.Time,
            WarpAvailableTime = (ulong)UnixTime.Now,
        });
    }

    private static Task SendFailAsync(PacketContext ctx, uint reason) =>
        ctx.SendAsync(
            PacketType.GameClientFailMagicSquareRoomChange,
            new GAME_CLIENT_FAIL_MAGIC_SQUARE_ROOM_CHANGE { FailReason = reason });
}
