using Mistgate.Domain.Growth;
using Mistgate.Game.Characters;
using Mistgate.Game.Growth;
using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Character;

/// <summary>
/// CLIENT_GAME_CHARACTER_INVEN -> INVEN_START {counts} + INVEN_DATA {items} + INVEN_END. This is the backpack; its size
/// is the base plus the slots bought with CLIENT_GAME_BUY_INVEN (GrowthKind.InvenExtend key 1, see BuyInvenHandler).
/// </summary>
[Packet(PacketType.ClientGameCharacterInven)]
public sealed class CharacterInvenHandler(CharacterService characters, GrowthService growth)
    : PacketHandler<_packet_c_characterInven>
{
    // Large inventories are split across several DATA packets (the client caps a packet at 16 KB).
    private const int ItemsPerPacket = 50;

    public override async Task HandleAsync(PacketContext ctx, _packet_c_characterInven req)
    {
        var character = await Current.LoadAsync(ctx, characters);
        var items = character?.Items ?? [];
        int boughtSlots = character is null
            ? 0
            : (await growth.FindAsync(character.Id, GrowthKind.InvenExtend, 1))?.Level ?? 0;

        await ctx.SendAsync(PacketType.GameClientCharacterInvenStart, new _packet_s_characterInven_start
        {
            MaxInvenCount = InventoryCapacity.BaseSlots + boughtSlots,
            ItemCount = items.Count,
            UseInvenCount = items.Count(item => !item.IsEquipped),
        });

        foreach (var chunk in items.Chunk(ItemsPerPacket))
        {
            var packet = new _packet_s_characterInven_date();
            packet.CharacterInvenItems.AddRange(chunk.Select(ItemViews.Item));

            await ctx.SendAsync(PacketType.GameClientCharacterInvenData, packet);
        }

        await ctx.SendAsync(PacketType.GameClientCharacterInvenEnd, new _packet_s_characterInven_end());
    }
}
