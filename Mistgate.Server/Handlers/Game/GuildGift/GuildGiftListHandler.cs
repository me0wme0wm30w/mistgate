using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.GuildGift;

/// <summary>
/// CLIENT_GAME_GUILD_GIFT_LIST (60483) -> GAME_CLIENT_GUILD_GIFT_LIST_START, GAME_CLIENT_GUILD_GIFT_LIST (chunks),
/// GAME_CLIENT_GUILD_GIFT_LIST_END.
/// </summary>
[Packet(PacketType.ClientGameGuildGiftList)]
public sealed class GuildGiftListHandler(GuildService guilds, GuildGiftService gifts)
    : PacketHandler<CLIENT_GAME_GUILD_GIFT_LIST>
{
    private const int ChunkSize = 50;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GUILD_GIFT_LIST req)
    {
        await ctx.SendAsync(
            PacketType.GameClientGuildGiftListStart,
            new GAME_CLIENT_GUILD_GIFT_LIST_START { GiftTapType = req.GiftTapType });

        if (ctx.Session.CharacterId is { } characterId)
        {
            var giftList = await gifts.ListAsync(characterId, (int)req.GiftTapType);
            await guilds.SaveAsync();

            foreach (var chunk in giftList.Chunk(ChunkSize))
            {
                var message = new GAME_CLIENT_GUILD_GIFT_LIST { GiftTapType = req.GiftTapType };
                message.GuildGiftList.AddRange(chunk.Select(GuildGiftService.View));
                await ctx.SendAsync(PacketType.GameClientGuildGiftList, message);
            }
        }

        await ctx.SendAsync(
            PacketType.GameClientGuildGiftListEnd,
            new GAME_CLIENT_GUILD_GIFT_LIST_END { GiftTapType = req.GiftTapType });
    }
}
