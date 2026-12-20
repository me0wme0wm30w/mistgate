using Mistgate.Game.Guilds;
using Mistgate.Game.Items;
using Mistgate.Game.UserEvents;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Guild;

/// <summary>
/// CLIENT_GAME_PAINTING_GUILD_TRADE_EXCHANGE_COMPLETE (60644) -> GAME_CLIENT_PAINTING_GUILD_TRADE_EXCHANGE_COMPLETE.
/// The owner collects the delivered items.
/// </summary>
[Packet(PacketType.ClientGamePaintingGuildTradeExchangeComplete)]
public sealed class PaintingGuildTradeExchangeCompleteHandler(
    PaintingGuildTradeService trades,
    InventoryService inventory) : PacketHandler<CLIENT_GAME_PAINTING_GUILD_TRADE_EXCHANGE_COMPLETE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_PAINTING_GUILD_TRADE_EXCHANGE_COMPLETE req)
    {
        var reply = new GAME_CLIENT_PAINTING_GUILD_TRADE_EXCHANGE_COMPLETE { UserEventId = req.UserEventId };
        var trade = await trades.FindAsync((long)req.PaintingGuildTradeUid);

        var isOwnDeliveredTrade = ctx.Session.CharacterId is { } characterId
            && trade is not null
            && trade.OwnerCharacterId == characterId
            && trade.Exchanged;
        if (!isOwnDeliveredTrade)
        {
            reply.Result = GuildService.ErrorCode(PacketError.PaintingGuildTradeInvalidExchange);
        }
        else if (trade!.Complete || !await trades.TryCompleteAsync(trade))
        {
            reply.Result = GuildService.ErrorCode(PacketError.PaintingGuildTradeAlreadyExchange);
        }
        else
        {
            var item = await inventory.AddItemAsync(
                trade.OwnerCharacterId,
                trade.ExchangeItemId,
                trade.ExchangeItemCount);
            await inventory.SaveAsync();

            reply.UpdateItems.Add(InventoryService.View(item));
            reply.RewardUpdateItems.Add(new _simple_item_info
            {
                Itemindex = trade.ExchangeItemId,
                Itemcount = trade.ExchangeItemCount,
            });
        }

        await ctx.SendAsync(PacketType.GameClientPaintingGuildTradeExchangeComplete, reply);
    }
}
