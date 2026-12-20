using Mistgate.Game.Items;
using Mistgate.Game.Trade;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Trade;

/// <summary>
/// CLIENT_GAME_REGISTER_CANCEL -> takes unsold listings back (GAME_CLIENT_REGISTER_CANCEL_ITEM_DATA {items}) +
/// GAME_CLIENT_REGISTER_CANCEL.
/// </summary>
[Packet(PacketType.ClientGameRegisterCancel)]
public sealed class RegisterCancelHandler(TradeService trade) : PacketHandler<CLIENT_GAME_REGISTER_CANCEL>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_REGISTER_CANCEL req)
    {
        if (ctx.Session.CharacterId is not { } me) return;

        var (result, items) = await trade.CancelAsync(me, req.TradeUidList);

        if (items.Count > 0)
        {
            var itemData = new GAME_CLIENT_REGISTER_CANCEL_ITEM_DATA();
            itemData.PurchaseItem.AddRange(items.Select(InventoryService.View));
            await ctx.SendAsync(PacketType.GameClientRegisterCancelItemData, itemData);
        }

        await ctx.SendAsync(PacketType.GameClientRegisterCancel, new GAME_CLIENT_REGISTER_CANCEL { Result = result });
    }
}
