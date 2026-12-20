using Mistgate.Game.Guilds;
using Mistgate.Game.Items;
using Mistgate.Game.UserEvents;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Guild;

/// <summary>
/// CLIENT_GAME_PAINTING_GUILD_TRADE_REG (60640) -> GAME_CLIENT_PAINTING_GUILD_TRADE_REG. Put items up for a guild trade
/// (taken from the inventory). Both items are pieces of the open painting event's painting and both counts are positive;
/// the offered count must be in the stack.
/// </summary>
[Packet(PacketType.ClientGamePaintingGuildTradeReg)]
public sealed class PaintingGuildTradeRegHandler(
    GuildService guilds,
    PaintingGuildTradeService trades,
    InventoryService inventory) : PacketHandler<CLIENT_GAME_PAINTING_GUILD_TRADE_REG>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_PAINTING_GUILD_TRADE_REG req)
    {
        var reply = new GAME_CLIENT_PAINTING_GUILD_TRADE_REG { UserEventId = req.UserEventId };
        var item = ctx.Session.CharacterId is { } characterId
            ? await inventory.FindAsync(characterId, (long)req.RegItemUid)
            : null;

        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var member))
        {
            reply.Result = GuildService.ErrorCode(PacketError.GuildNotMember);
        }
        else if (item is null || item.IsEquipped || item.IsLocked)
        {
            reply.Result = GuildService.ErrorCode(PacketError.ItemNotEnoughCount);
        }
        else if (trades.OfferError(req, item.ItemIndex) is var offerError && offerError != PacketError.None)
        {
            reply.Result = GuildService.ErrorCode(offerError);
        }
        else if (await trades.OpenCountAsync(member.CharacterId, req.UserEventId)
            >= PaintingGuildTradeService.MaxOpenPerUser)
        {
            reply.Result = GuildService.ErrorCode(PacketError.PaintingGuildTradeLimitCount);
        }
        else if (!inventory.Consume(item, (int)req.RegItemCount))
        {
            reply.Result = GuildService.ErrorCode(PacketError.ItemNotEnoughCount);
        }
        else
        {
            trades.Add(
                guild.Id,
                req.UserEventId,
                member.CharacterId,
                item.ItemIndex,
                (int)req.RegItemCount,
                (int)req.ExchangeItemId,
                (int)req.ExchangeItemCount);
            await inventory.SaveAsync();
            reply.UpdateStackItems.Add(InventoryService.Stack(item));
        }

        await ctx.SendAsync(PacketType.GameClientPaintingGuildTradeReg, reply);
    }
}
