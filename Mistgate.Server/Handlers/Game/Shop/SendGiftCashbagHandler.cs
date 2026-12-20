using Mistgate.Game.Shops;
using Mistgate.Net.Handling;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Shop;

/// <summary>
/// CLIENT_GAME_SEND_GIFT_CASHBAG {CharacterUid, SendGiftInfos} -> moves cash-bag entries to the target character ->
/// GAME_CLIENT_SEND_GIFT_CASHBAG.
/// </summary>
[Packet(PacketType.ClientGameSendGiftCashbag)]
public sealed class SendGiftCashbagHandler(CashbagService cashbag, GameDbContext db)
    : PacketHandler<CLIENT_GAME_SEND_GIFT_CASHBAG>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_SEND_GIFT_CASHBAG req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        var names = db.Characters
            .Where(character => character.Id == characterId || character.Id == req.CharacterUid)
            .Select(character => new { character.Id, character.Name })
            .ToList();
        var target = names.FirstOrDefault(entry => entry.Id == req.CharacterUid);

        var reply = new GAME_CLIENT_SEND_GIFT_CASHBAG();

        if (target is null || req.CharacterUid == characterId)
        {
            reply.Result = (uint)PacketError.CommonNotExistTargetUser;
        }
        else
        {
            var senderName = names.FirstOrDefault(entry => entry.Id == characterId)?.Name ?? "";
            var sentGifts = await cashbag.SendGiftAsync(characterId, target.Id, senderName, target.Name, req.SendGiftInfos);

            reply.SendGiftInfos.AddRange(sentGifts);
        }

        await ctx.SendAsync(PacketType.GameClientSendGiftCashbag, reply);

        if (reply.Result == 0)
        {
            await ctx.SendAsync(PacketType.GameClientCharacterCashbagData, await cashbag.CashbagDataAsync(characterId));
        }
    }
}
