using Mistgate.Game.Guilds;
using Mistgate.Game.Items;
using Mistgate.Game.UserEvents;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Guild;

/// <summary>
/// CLIENT_GAME_PAINTING_GUILD_TRADE_EXCHANGE (60642) -> GAME_CLIENT_PAINTING_GUILD_TRADE_EXCHANGE. Another guild member
/// answers a trade: pays the requested items and receives the offered ones; the owner is notified to collect.
/// </summary>
[Packet(PacketType.ClientGamePaintingGuildTradeExchange)]
public sealed class PaintingGuildTradeExchangeHandler(
    GuildService guilds,
    PaintingGuildTradeService trades,
    InventoryService inventory) : PacketHandler<CLIENT_GAME_PAINTING_GUILD_TRADE_EXCHANGE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_PAINTING_GUILD_TRADE_EXCHANGE req)
    {
        var reply = new GAME_CLIENT_PAINTING_GUILD_TRADE_EXCHANGE { UserEventId = req.UserEventId };
        var trade = await trades.FindAsync((long)req.PaintingGuildTradeUid);
        var payment = ctx.Session.CharacterId is { } characterId
            ? await inventory.FindAsync(characterId, (long)req.ExchangeItemUid)
            : null;

        var mine = await guilds.MineAsync(ctx.Session.CharacterId);
        if (mine is not (var guild, var member)
            || trade is null
            || trade.GuildId != guild.Id
            || trade.OwnerCharacterId == member.CharacterId)
        {
            reply.Result = GuildService.ErrorCode(PacketError.PaintingGuildTradeInvalidExchange);
        }
        else if (trade.Exchanged || trade.Complete)
        {
            reply.Result = GuildService.ErrorCode(PacketError.PaintingGuildTradeAlreadyExchange);
        }
        else if (trades.EventError(trade.UserEventId) is var eventError && eventError != PacketError.None)
        {
            reply.Result = GuildService.ErrorCode(eventError);
        }
        else if (payment is null
            || payment.ItemIndex != trade.ExchangeItemId
            || req.ExchangeItemCount < trade.ExchangeItemCount
            || !inventory.Consume(payment, trade.ExchangeItemCount))
        {
            reply.Result = GuildService.ErrorCode(PacketError.ItemNotEnoughCount);
        }
        else if (!await trades.TryClaimAsync(trade, member.CharacterId))
        {
            reply.Result = GuildService.ErrorCode(PacketError.PaintingGuildTradeAlreadyExchange);
        }
        else
        {
            var received = await inventory.AddItemAsync(member.CharacterId, trade.RegItemId, trade.RegItemCount);
            await inventory.SaveAsync();

            reply.UpdateStackItems.Add(InventoryService.Stack(payment));
            reply.UpdateItems.Add(InventoryService.View(received));
            reply.RewardUpdateItems.Add(new _simple_item_info
            {
                Itemindex = trade.RegItemId,
                Itemcount = trade.RegItemCount,
            });

            var ownerList = await trades.ListMessageAsync(guild.Id, trade.UserEventId);
            await guilds.SendAsync(trade.OwnerCharacterId, PacketType.GameClientPaintingGuildTradeDataList, ownerList);
        }

        await ctx.SendAsync(PacketType.GameClientPaintingGuildTradeExchange, reply);
    }
}
