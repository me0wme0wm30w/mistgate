using Mistgate.Game.Instances;
using Mistgate.Game.Rewards;
using Mistgate.Game.Warp;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.BlackdragonDungeon;

/// <summary>
/// CLIENT_GAME_ENTER_BLACKDRAGON_DUNGEON {EnterDungeonId} (no reply) -> level + entry item (BLACKDRAGON_DUNGEON),
/// records the stay, warps to PositionLocation.
/// </summary>
[Packet(PacketType.ClientGameEnterBlackdragonDungeon)]
public sealed class EnterBlackdragonDungeonHandler(DungeonService dungeons, WarpService warps, GameTables data)
    : PacketHandler<CLIENT_GAME_ENTER_BLACKDRAGON_DUNGEON>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_ENTER_BLACKDRAGON_DUNGEON req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var row = data.Table("BLACKDRAGON_DUNGEON").Find("BdragonID", req.EnterDungeonId);
        if (row is null)
        {
            ctx.Log.LogDebug("black dragon dungeon {Id} unknown", req.EnterDungeonId);
            return;
        }

        var stageId = row.Int("StageId");
        var (result, bag, stay) = await dungeons.EnterAsync(
            characterId,
            DungeonService.BlackDragon,
            req.EnterDungeonId,
            stageId,
            0,
            0,
            0,
            row.Long("NeedEnterItemID"),
            row.Int("NeedEnterItemCount"),
            row.Int("MinLevel"),
            row.Int("BDragonTimer"));
        await RewardPush.SendAsync(ctx, bag);

        if (result != 0 || stay is null)
        {
            ctx.Log.LogDebug("black dragon enter refused: {Result}", result);
            return;
        }

        var target = warps.Location(row.Int("PositionLocation")) ?? warps.StartOf(stageId);
        if (target is not null)
        {
            await warps.WarpAsync(ctx, target);
        }
    }
}
