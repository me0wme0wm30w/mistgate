using Mistgate.Game;
using Mistgate.Game.Characters;
using Mistgate.Game.Instances;
using Mistgate.Game.Rewards;
using Mistgate.Game.Warp;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.MagicSquare;

/// <summary>
/// CLIENT_GAME_CHANGE_ROOM_IN_MAGIC_SQUARE (no own reply) -> warps to another MAGICSQUARESTAGE room of the current
/// square; failures push GAME_CLIENT_FAIL_MAGIC_SQUARE_ROOM_CHANGE.
/// </summary>
[Packet(PacketType.ClientGameChangeRoomInMagicSquare)]
public sealed class ChangeRoomInMagicSquareHandler(
    DungeonService dungeons,
    WarpService warps,
    GameTables data,
    ContentProgressService progress) : PacketHandler<CLIENT_GAME_CHANGE_ROOM_IN_MAGIC_SQUARE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHANGE_ROOM_IN_MAGIC_SQUARE req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var stay = await dungeons.StayAsync(characterId, DungeonService.MagicSquare);
        if (stay is null || stay.Value == 0)
        {
            await SendFailAsync(ctx, (uint)PacketError.MagicSquareNotInMagicSquare);
            return;
        }

        if (stay.Time > 0 && stay.Time <= UnixTime.Now)
        {
            await SendFailAsync(ctx, (uint)PacketError.MagicSquareContentsTimeEnd);
            return;
        }

        var rooms = data.Table("MAGICSQUARESTAGE")
            .Where("MagicSquareId", stay.Value)
            .Where(room => room.Int("StageId") != stay.Value2)
            .ToList();
        if (rooms.Count == 0)
        {
            await SendFailAsync(ctx, (uint)PacketError.MagicSquareWrongStage);
            return;
        }

        var room = rooms[Random.Shared.Next(rooms.Count)];
        var target = PickTarget(room);
        var warpResult = target is null ? (int)PacketError.MagicSquareWrongStage : await warps.WarpAsync(ctx, target);
        if (warpResult != 0)
        {
            await SendFailAsync(ctx, (uint)warpResult);
            return;
        }

        stay.Value2 = room.Int("StageId");
        ContentProgressService.Touch(stay);
        await progress.SaveAsync();

        await ctx.SendAsync(PacketType.GameClientMagicSquareTime, new GAME_CLIENT_MAGIC_SQUARE_TIME
        {
            ExitTime = (ulong)stay.Time,
            WarpAvailableTime = (ulong)UnixTime.Now,
        });
    }

    /// <summary>A random spawn location of the room, falling back to the start of its stage.</summary>
    private WarpTarget? PickTarget(CsvRow room)
    {
        var locations = RewardService.Longs(room, "PositionLocation");
        var location = locations.Length > 0
            ? warps.Location((int)locations[Random.Shared.Next(locations.Length)])
            : null;

        return location ?? warps.StartOf(room.Int("StageId"));
    }

    private static Task SendFailAsync(PacketContext ctx, uint reason) =>
        ctx.SendAsync(
            PacketType.GameClientFailMagicSquareRoomChange,
            new GAME_CLIENT_FAIL_MAGIC_SQUARE_ROOM_CHANGE { FailReason = reason });
}
