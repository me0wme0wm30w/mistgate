using Mistgate.Game.Instances;
using Mistgate.Game.Rewards;
using Mistgate.Game.Warp;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.SecretDungeon;

/// <summary>
/// CLIENT_GAME_ENTER_SECRET_DUNGEON {EnterSecretDungeonId} (no own reply) -> pays tickets (SECRET_DUNGEON NeedEnter*),
/// records
/// the stay, warps in, pushes GAME_CLIENT_SECRET_DUNGEON_EXIT_TIME.
/// </summary>
[Packet(PacketType.ClientGameEnterSecretDungeon)]
public sealed class EnterSecretDungeonHandler(DungeonService dungeons, WarpService warps, GameTables data)
    : PacketHandler<CLIENT_GAME_ENTER_SECRET_DUNGEON>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_ENTER_SECRET_DUNGEON req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        var row = data.Table("SECRET_DUNGEON").Find("RowId", req.EnterSecretDungeonId);
        if (row is null)
        {
            ctx.Log.LogDebug("secret dungeon {Id} unknown", req.EnterSecretDungeonId);
            return;
        }

        var (result, bag, stay) = await dungeons.EnterAsync(
            characterId,
            DungeonService.Secret,
            req.EnterSecretDungeonId,
            stageId: row.Int("StageID"),
            needType: row.Int("NeedEnterType"),
            needSub: row.Long("NeedEnterTypeSub"),
            needCount: row.Int("NeedEnterCount"),
            needItem: 0,
            needItemCount: 0,
            minLevel: 0,
            timerSeconds: row.Int("SDgnTimer"));
        await RewardPush.SendAsync(ctx, bag);

        if (result != 0 || stay is null)
        {
            ctx.Log.LogDebug("secret dungeon enter refused: {Result}", result);
            return;
        }

        var target = warps.Location(row.Int("SDgnLocationID")) ?? warps.StartOf(row.Int("StageID"));
        if (target is not null)
        {
            await warps.WarpAsync(ctx, target);
        }

        var exitTime = new GAME_CLIENT_SECRET_DUNGEON_EXIT_TIME { ExitTime = (ulong)stay.Time };
        await ctx.SendAsync(PacketType.GameClientSecretDungeonExitTime, exitTime);
    }
}
