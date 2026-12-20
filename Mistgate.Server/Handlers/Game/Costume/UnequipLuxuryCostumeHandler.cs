using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;
using Mistgate.Game.Items;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Costume;

/// <summary>CLIENT_GAME_UNEQUIP_LUXURY_COSTUME {un_equip_item_uid} -> GAME_CLIENT_UNEQUIP_LUXURY_COSTUME.</summary>
[Packet(PacketType.ClientGameUnequipLuxuryCostume)]
public sealed class UnequipLuxuryCostumeHandler(GrowthService growth, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_UNEQUIP_LUXURY_COSTUME>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_UNEQUIP_LUXURY_COSTUME req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var rows = await growth.UnbindValueAsync(characterId, BindingKind.LuxuryCostume, (long)req.UnEquipItemUid);
        if (rows.Count > 0)
        {
            await growth.SaveAsync();
        }

        await ctx.SendAsync(PacketType.GameClientUnequipLuxuryCostume, new GAME_CLIENT_UNEQUIP_LUXURY_COSTUME
        {
            Result = rows.Count > 0 ? 0u : (uint)ItemOpsService.ErrNotFound,
            LuxuryParts = (uint)(rows.FirstOrDefault()?.Slot ?? 0),
            UnEquipItemUid = req.UnEquipItemUid,
        });

        await stats.PushAsync(ctx, ctx.Session.CharacterId ?? 0);
    }
}
