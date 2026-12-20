using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.GuildGift;

/// <summary>
/// CLIENT_GAME_OPEN_GUILD_GIFT_DELETE (60485) -> GAME_CLIENT_OPEN_GUILD_GIFT_DELETE. Clear the already opened gifts of a
/// tab.
/// </summary>
[Packet(PacketType.ClientGameOpenGuildGiftDelete)]
public sealed class OpenGuildGiftDeleteHandler(GuildService guilds, GuildGiftService gifts)
    : PacketHandler<CLIENT_GAME_OPEN_GUILD_GIFT_DELETE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_OPEN_GUILD_GIFT_DELETE req)
    {
        var reply = new GAME_CLIENT_OPEN_GUILD_GIFT_DELETE { GiftTapType = req.GiftTapType };

        if (ctx.Session.CharacterId is { } characterId)
        {
            var giftList = await gifts.ListAsync(characterId, (int)req.GiftTapType);
            var opened = giftList.Where(gift => gift.IsOpen).ToList();

            gifts.Delete(opened);
            await guilds.SaveAsync();

            reply.DeleteGiftList.AddRange(opened.Select(gift => (ulong)gift.Id));
        }

        await ctx.SendAsync(PacketType.GameClientOpenGuildGiftDelete, reply);
    }
}
