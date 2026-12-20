using Mistgate.Game;
using Mistgate.Game.Growth;
using Mistgate.Game.Items;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.GreatBuilding;

/// <summary>
/// CLIENT_GAME_UPGRADE_ACCELERATION (60581) -> GAME_CLIENT_UPGRADE_ACCELERATION. Spend one acceleration item
/// (use_item_id, an ITEM_UNSEALING_ACCELERATION row) to cut its AccelerationTime minutes off a running upgrade.
/// </summary>
[Packet(PacketType.ClientGameUpgradeAcceleration)]
public sealed class UpgradeAccelerationHandler(GreatBuildingService buildings, InventoryService inventory, GameTables data)
    : PacketHandler<CLIENT_GAME_UPGRADE_ACCELERATION>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_UPGRADE_ACCELERATION req)
    {
        var reply = new GAME_CLIENT_UPGRADE_ACCELERATION { BuildingUid = req.BuildingUid };
        var buildingId = (int)req.BuildingUid;
        if (ctx.Session.CharacterId is not { } characterId || buildings.Def(buildingId) is null)
        {
            reply.Result = (uint)PacketError.GreatBuildingNotFoundBuilding;
            await Reply(ctx, reply);
            return;
        }

        var building = await buildings.GetAsync(characterId, buildingId);
        var inventoryItems = await inventory.ListAsync(characterId);
        var item = inventoryItems.FirstOrDefault(owned => owned.ItemIndex == (int)req.UseItemId && !owned.IsEquipped);
        var minutes = data.Table("ITEM_UNSEALING_ACCELERATION").Find("ItemId", req.UseItemId)?.Long("AccelerationTime") ?? 0;

        if (building.UpgradeEndAt == 0)
        {
            reply.Result = (uint)PacketError.GreatBuildingUpgradeNotInProgress;
        }
        else if (minutes <= 0 || item is null || !inventory.Consume(item, 1))
        {
            reply.Result = (uint)PacketError.ItemNotEnoughCount;
        }
        else
        {
            building.UpgradeEndAt = Math.Max(UnixTime.Now, building.UpgradeEndAt - minutes * 60L);
            reply.DelItem = InventoryService.Stack(item);
            reply.RemainTime = (ulong)Math.Max(0, building.UpgradeEndAt - UnixTime.Now);
            await buildings.SaveAsync();
        }

        await Reply(ctx, reply);
    }

    private static Task Reply(PacketContext ctx, GAME_CLIENT_UPGRADE_ACCELERATION reply) =>
        ctx.SendAsync(PacketType.GameClientUpgradeAcceleration, reply);
}
