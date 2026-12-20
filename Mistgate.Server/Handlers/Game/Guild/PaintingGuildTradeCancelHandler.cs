using Mistgate.Game.Guilds;
using Mistgate.Game.Items;
using Mistgate.Game.UserEvents;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Guild;

/// <summary>
/// CLIENT_GAME_PAINTING_GUILD_TRADE_CANCEL (60643) -> GAME_CLIENT_PAINTING_GUILD_TRADE_CANCEL. Withdraw an unanswered
/// trade; the offer comes back (taken back, not an item obtained). A trade answered meanwhile stays answered.
/// </summary>
[Packet(PacketType.ClientGamePaintingGuildTradeCancel)]
public sealed class PaintingGuildTradeCancelHandler(PaintingGuildTradeService trades, InventoryService inventory)
    : PacketHandler<CLIENT_GAME_PAINTING_GUILD_TRADE_CANCEL>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_PAINTING_GUILD_TRADE_CANCEL req)
    {
        var reply = new GAME_CLIENT_PAINTING_GUILD_TRADE_CANCEL { UserEventId = req.UserEventId };
        var trade = await trades.FindAsync((long)req.PaintingGuildTradeUid);

        if (ctx.Session.CharacterId is not { } characterId || trade is null || trade.OwnerCharacterId != characterId)
        {
            reply.Result = GuildService.ErrorCode(PacketError.PaintingGuildTradeInvalidExchange);
        }
        else if (trade.Exchanged || trade.Complete)
        {
            reply.Result = GuildService.ErrorCode(PacketError.PaintingGuildTradeAlreadyExchange);
        }
        else if (!await trades.TryWithdrawAsync(trade, characterId))
        {
            reply.Result = GuildService.ErrorCode(PacketError.PaintingGuildTradeAlreadyExchange);
        }
        else
        {
            var item = await inventory.AddItemAsync(characterId, trade.RegItemId, trade.RegItemCount, obtained: false);
            await inventory.SaveAsync();
            reply.UpdateItems.Add(InventoryService.View(item));
        }

        await ctx.SendAsync(PacketType.GameClientPaintingGuildTradeCancel, reply);
    }
}
