using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;
using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_MAKE_ITEM_AGENCY_INFOS -> WORLD_CLIENT_MAKE_ITEM_AGENCY_INFOS: make / try counters for every
/// ITEM_MAKE_AGENCY recipe.
/// </summary>
[Packet(PacketType.ClientGameMakeItemAgencyInfos)]
public sealed class MakeItemAgencyInfosHandler(ItemOpsService itemOps, GrowthService growth)
    : PacketHandler<CLIENT_GAME_MAKE_ITEM_AGENCY_INFOS>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_MAKE_ITEM_AGENCY_INFOS req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var counters = (await growth.ListAsync(characterId, GrowthKind.MakeCount)).ToDictionary(entry => entry.Key);

        var reply = new WORLD_CLIENT_MAKE_ITEM_AGENCY_INFOS();
        foreach (var recipe in itemOps.Table("ITEM_MAKE_AGENCY").Rows)
        {
            int makeId = recipe.Int("ItemMakeId");
            var counter = counters.GetValueOrDefault(makeId);
            reply.MakeItemAgencyInfos.Add(new _make_item_agency_info
            {
                MakeitemIndex = makeId,
                MakeitemMakeCount = counter?.Level ?? 0,
                MakeitemTryMakeCount = (int)(counter?.Exp ?? 0),
                MakeitemWorldMakeCount = counter?.Level ?? 0,
            });
        }

        await ctx.SendAsync(PacketType.WorldClientMakeItemAgencyInfos, reply);
    }
}
