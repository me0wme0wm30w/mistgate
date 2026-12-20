using Mistgate.Domain.Items;
using Mistgate.Game.Guilds;
using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.GuildGift;

/// <summary>
/// CLIENT_GAME_GUILD_GIFT_OPEN_ALL (60487) -> GAME_CLIENT_GUILD_GIFT_OPEN_ALL_START, GAME_CLIENT_GUILD_GIFT_OPEN_ALL,
/// GAME_CLIENT_GUILD_GIFT_OPEN_ALL_END.
/// </summary>
[Packet(PacketType.ClientGameGuildGiftOpenAll)]
public sealed class GuildGiftOpenAllHandler(GuildService guilds, GuildGiftService gifts)
    : PacketHandler<CLIENT_GAME_GUILD_GIFT_OPEN_ALL>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GUILD_GIFT_OPEN_ALL req)
    {
        await ctx.SendAsync(
            PacketType.GameClientGuildGiftOpenAllStart,
            new GAME_CLIENT_GUILD_GIFT_OPEN_ALL_START { GiftTapType = req.GiftTapType });

        var end = new GAME_CLIENT_GUILD_GIFT_OPEN_ALL_END { GiftTapType = req.GiftTapType };
        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var member))
        {
            end.Result = GuildService.ErrorCode(PacketError.GuildNotMember);
        }
        else
        {
            var items = new List<InventoryItem>();
            var costs = new List<_cost_info>();
            var giftList = await gifts.ListAsync(member.CharacterId, (int)req.GiftTapType);
            var unopened = giftList.Where(gift => !gift.IsOpen).ToList();

            foreach (var gift in unopened)
            {
                await gifts.OpenAsync(guild, gift, items, costs);
            }

            await guilds.SaveAsync();

            var message = new GAME_CLIENT_GUILD_GIFT_OPEN_ALL { GiftTapType = req.GiftTapType };
            message.GuildGiftInfos.AddRange(unopened.Select(GuildGiftService.View));
            message.UpdateItems.AddRange(items.Select(InventoryService.View));
            message.CostInfos.AddRange(costs);
            await ctx.SendAsync(PacketType.GameClientGuildGiftOpenAll, message);
        }

        await ctx.SendAsync(PacketType.GameClientGuildGiftOpenAllEnd, end);
    }
}
