using Mistgate.Game.Instances;
using Mistgate.Game.Rewards;
using Mistgate.Game.Warp;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.BlackdragonDungeon;

/// <summary>
/// CLIENT_GAME_LEAVE_BLACKDRAGON_DUNGEON (no reply) -> ends the stay (counts a clear) and warps to ExitLocationId.
/// </summary>
[Packet(PacketType.ClientGameLeaveBlackdragonDungeon)]
public sealed class LeaveBlackdragonDungeonHandler(
    DungeonService dungeons,
    WarpService warps,
    RewardService rewards,
    GameTables data)
    : PacketHandler<CLIENT_GAME_LEAVE_BLACKDRAGON_DUNGEON>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_LEAVE_BLACKDRAGON_DUNGEON req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var (dungeonId, stage) = await dungeons.LeaveAsync(characterId, DungeonService.BlackDragon);
        if (dungeonId == 0)
        {
            return;
        }

        var row = data.Table("BLACKDRAGON_DUNGEON").Find("BdragonID", dungeonId);
        var exit = row is null ? null : warps.Location(row.Int("ExitLocationId"));
        var target = exit ?? warps.Return(stage, await rewards.ClassIdAsync(characterId));

        var warpResult = await warps.WarpAsync(ctx, target);
        if (warpResult != 0)
        {
            ctx.Log.LogWarning("leave black dragon {Dungeon}: warp failed {Result}", dungeonId, warpResult);
        }
    }
}
