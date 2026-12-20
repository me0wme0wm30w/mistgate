using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;
using Mistgate.Game.Items;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Costume;

/// <summary>
/// CLIENT_GAME_EQUIP_LUXURY_COSTUME {equip_item_uid}: wear a luxury costume item (ITEM MainType 11; part = SubType)
/// -> GAME_CLIENT_EQUIP_LUXURY_COSTUME {luxury_parts, un_equip_item_uid}.
/// </summary>
[Packet(PacketType.ClientGameEquipLuxuryCostume)]
public sealed class EquipLuxuryCostumeHandler(ItemOpsService itemOps, GrowthService growth, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_EQUIP_LUXURY_COSTUME>
{
    public const int LuxuryCostumeMainType = 11;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_EQUIP_LUXURY_COSTUME req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var item = await itemOps.FindAsync(characterId, req.EquipItemUid);
        var definition = item is null ? null : itemOps.Def(item.ItemIndex);

        var reply = new GAME_CLIENT_EQUIP_LUXURY_COSTUME { EquipItemUid = req.EquipItemUid };
        if (definition is null)
        {
            reply.Result = ItemOpsService.ErrNotFound;
        }
        else if (definition.Int("MainType") != LuxuryCostumeMainType)
        {
            reply.Result = ItemOpsService.ErrState;
        }
        else
        {
            int parts = definition.Int("SubType");
            var equipItemUid = (long)req.EquipItemUid;
            long previous = await growth.BindAsync(characterId, BindingKind.LuxuryCostume, 0, parts, equipItemUid);
            await growth.SaveAsync();

            reply.LuxuryParts = (uint)parts;
            reply.UnEquipItemUid = previous == (long)req.EquipItemUid ? 0 : (ulong)previous;
        }

        await ctx.SendAsync(PacketType.GameClientEquipLuxuryCostume, reply);

        await stats.PushAsync(ctx, ctx.Session.CharacterId ?? 0);
    }
}
