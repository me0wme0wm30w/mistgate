using Mistgate.Domain.Items;
using Mistgate.Game.Guilds;
using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.GuildGift;

/// <summary>CLIENT_GAME_GUILD_GIFT_OPEN (60484) -> GAME_CLIENT_GUILD_GIFT_OPEN. Open one gift box.</summary>
[Packet(PacketType.ClientGameGuildGiftOpen)]
public sealed class GuildGiftOpenHandler(GuildService guilds, GuildGiftService gifts)
    : PacketHandler<CLIENT_GAME_GUILD_GIFT_OPEN>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GUILD_GIFT_OPEN req)
    {
        var reply = new GAME_CLIENT_GUILD_GIFT_OPEN();
        await Open(ctx, req, reply);

        await ctx.SendAsync(PacketType.GameClientGuildGiftOpen, reply);
    }

    private async Task Open(PacketContext ctx, CLIENT_GAME_GUILD_GIFT_OPEN req, GAME_CLIENT_GUILD_GIFT_OPEN reply)
    {
        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var member))
        {
            reply.Result = GuildService.ErrorCode(PacketError.GuildNotMember);
            return;
        }

        var gift = await gifts.FindAsync(member.CharacterId, (long)req.GiftUid);
        if (gift is null || gift.EndAt < DateTime.UtcNow)
        {
            reply.Result = GuildService.ErrorCode(PacketError.GuildItemNotExistItem);
            return;
        }

        if (gift.IsOpen)
        {
            reply.Result = GuildService.ErrorCode(PacketError.GuildItemNotExistItem);
            reply.GuildGiftInfo = GuildGiftService.View(gift);
            return;
        }

        var items = new List<InventoryItem>();
        var costs = new List<_cost_info>();
        await gifts.OpenAsync(guild, gift, items, costs);
        await guilds.SaveAsync();

        reply.GuildGiftInfo = GuildGiftService.View(gift);
        reply.UpdateItems.AddRange(items.Select(InventoryService.View));
        reply.CostInfos.AddRange(costs);
    }
}
