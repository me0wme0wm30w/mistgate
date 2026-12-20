using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;
using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_MAKE_ITEM_XDRACO_LIMIT_PACKAGE_INFOS -> made counts of the limited ITEM_XDRACO_MAKE recipes
/// (MakeLimitCount > 0).
/// </summary>
[Packet(PacketType.ClientGameMakeItemXdracoLimitPackageInfos)]
public sealed class MakeItemXdracoLimitPackageInfosHandler(ItemOpsService itemOps, GrowthService growth)
    : PacketHandler<CLIENT_GAME_MAKE_ITEM_XDRACO_LIMIT_PACKAGE_INFOS>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_MAKE_ITEM_XDRACO_LIMIT_PACKAGE_INFOS req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var madeCounts = (await growth.ListAsync(characterId, GrowthKind.MakeCount)).ToDictionary(entry => entry.Key);
        var limitedRecipes = itemOps.Table("ITEM_XDRACO_MAKE").Rows.Where(row => row.Int("MakeLimitCount") > 0);

        var reply = new GAME_CLIENT_MAKE_ITEM_XDRACO_LIMIT_PACKAGE_INFOS();
        foreach (var recipe in limitedRecipes)
        {
            int makeId = recipe.Int("ItemMakeId");
            reply.MakeItemXdracoLimitPacketInfos.Add(new _make_item_xdraco_limit_package_info
            {
                MakeitemIndex = makeId,
                MakeCount = madeCounts.GetValueOrDefault(makeId)?.Level ?? 0,
            });
        }

        await ctx.SendAsync(PacketType.GameClientMakeItemXdracoLimitPackageInfos, reply);
    }
}
