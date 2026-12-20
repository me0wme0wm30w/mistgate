using Mistgate.Game.Instances;
using Mistgate.Game.Rewards;
using Mistgate.Game.Warp;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.SecretDungeon;

/// <summary>
/// CLIENT_GAME_LEAVE_SECRET_DUNGEON (no reply) -> ends the stay (counts a clear) and warps back to the stage return
/// point.
/// </summary>
[Packet(PacketType.ClientGameLeaveSecretDungeon)]
public sealed class LeaveSecretDungeonHandler(
    DungeonService dungeons,
    WarpService warps,
    RewardService rewards,
    GameTables data)
    : PacketHandler<CLIENT_GAME_LEAVE_SECRET_DUNGEON>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_LEAVE_SECRET_DUNGEON req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        var (dungeonId, stage) = await dungeons.LeaveAsync(characterId, DungeonService.Secret);
        if (stage == 0 && data.Table("SECRET_DUNGEON").Find("RowId", dungeonId) is { } row)
        {
            stage = row.Int("StageId");
        }

        if (dungeonId == 0)
        {
            ctx.Log.LogDebug("leave Secret: not inside");
            return;
        }

        var returnPoint = warps.Return(stage, await rewards.ClassIdAsync(characterId));
        var warpResult = await warps.WarpAsync(ctx, returnPoint);

        if (warpResult != 0)
        {
            ctx.Log.LogWarning("leave Secret {Dungeon}: warp failed {Result}", dungeonId, warpResult);
        }
    }
}
