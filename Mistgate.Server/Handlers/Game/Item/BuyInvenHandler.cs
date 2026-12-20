using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;
using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_BUY_INVEN {buyCount}: buy backpack slots. Price per slot from INVENTORY_EXTEND_VALUE (InventoryType 1,
/// by section), capped by INVENTORY_EXTEND.InventoryMaxCount -> GAME_CLIENT_BUY_INVEN {buyCount, MaxInvenCount,
/// costinfo}.
/// </summary>
[Packet(PacketType.ClientGameBuyInven)]
public sealed class BuyInvenHandler(ItemOpsService itemOps, GrowthService growth) : PacketHandler<_packet_c_buyInven>
{
    private const int BackpackInventoryType = 1;
    private const int DefaultMaxSlots = 999;

    public override async Task HandleAsync(PacketContext ctx, _packet_c_buyInven req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var extension = await growth.GetAsync(characterId, GrowthKind.InvenExtend, 1);
        int baseSlots = InventoryCapacity.BaseSlots;

        var extendRow = itemOps.Table("INVENTORY_EXTEND")
            .Where("InventoryType", BackpackInventoryType)
            .FirstOrDefault();
        int maxSlots = extendRow?.Int("InventoryMaxCount") is > 0 and var tableMax ? tableMax : DefaultMaxSlots;
        int buyCount = Math.Clamp(req.BuyCount, 0, Math.Max(0, maxSlots - baseSlots - extension.Level));

        var reply = new _packet_s_buyInven { BuyCount = 0, MaxInvenCount = baseSlots + extension.Level };
        if (buyCount > 0)
        {
            var costs = SlotCosts(baseSlots + extension.Level, buyCount);
            var changes = new ItemChanges();
            if (await itemOps.ChargeAsync(characterId, changes, costs: costs) == ItemOpsService.Ok)
            {
                extension.Level += buyCount;
                await itemOps.SaveAsync();

                reply.BuyCount = buyCount;
                reply.MaxInvenCount = baseSlots + extension.Level;
                reply.Costinfo.AddRange(changes.Costs);
            }
        }

        await ctx.SendAsync(PacketType.GameClientBuyInven, reply);
    }

    /// <summary>The price of each new slot after <paramref name="ownedSlots"/>, taken from its section's row.</summary>
    private List<(int, long)> SlotCosts(int ownedSlots, int buyCount)
    {
        var sections = itemOps.Table("INVENTORY_EXTEND_VALUE")
            .Where("InventoryType", BackpackInventoryType)
            .OrderBy(row => row.Int("SectionCountMax"))
            .ToList();

        var costs = new List<(int, long)>();
        for (int n = 1; n <= buyCount; n++)
        {
            int slot = ownedSlots + n;
            var section = sections.FirstOrDefault(row => slot <= row.Int("SectionCountMax")) ?? sections.LastOrDefault();
            if (section is not null)
            {
                costs.Add((section.Int("ExtendValueType"), section.Long("ExtendValue")));
            }
        }

        return costs;
    }
}
