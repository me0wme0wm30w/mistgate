using Mistgate.Domain.Mail;
using Mistgate.Game.Items;
using Mistgate.Game.Mail;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Mail;

/// <summary>
/// CLIENT_GAME_MAIL_RECV_GIFT_ALL -> grants every pending attachment (of the mail type, 0 = all);
/// MAIL_RECV_GIFT_ALL_GIFT_INFO + _UPDATE_INFO.
/// </summary>
[Packet(PacketType.ClientGameMailRecvGiftAll)]
public sealed class MailRecvGiftAllHandler(MailService mail) : PacketHandler<CLIENT_GAME_MAIL_RECV_GIFT_ALL>
{
    private const uint AllMailTypes = 0;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_MAIL_RECV_GIFT_ALL req)
    {
        if (ctx.Session.CharacterId is not { } me) return;

        var mailbox = await mail.ListAsync(me);
        var pending = mailbox
            .Where(item => item.HasPendingGift)
            .Where(item => req.MailType == AllMailTypes || item.MailType == (int)req.MailType)
            .ToList();

        var claim = await mail.ClaimAsync(me, pending);

        await ctx.SendAsync(PacketType.GameClientMailRecvGiftAllGiftInfo, GiftInfo(claim, req.MailType));
        await ctx.SendAsync(PacketType.GameClientMailRecvGiftAllUpdateInfo, UpdateInfo(claim, req.MailType));
    }

    private static GAME_CLIENT_MAIL_RECV_GIFT_ALL_GIFT_INFO GiftInfo(MailClaim claim, uint mailType)
    {
        var gifts = new GAME_CLIENT_MAIL_RECV_GIFT_ALL_GIFT_INFO { IsStart = true, IsEnd = true, MailType = mailType };
        foreach (var attachment in claim.Gifts)
        {
            if (attachment.Kind == MailAttachmentKind.Currency)
            {
                gifts.GiftCost.Add(new _cost_info { CostSubType = attachment.Index, CurrentValue = attachment.Count });
            }
            else
            {
                gifts.GiftItem.Add(new _simple_item_info
                {
                    Itemindex = attachment.Index,
                    Itemcount = (int)attachment.Count,
                    ItemSmeltingLevel = attachment.SmeltingLevel,
                });
            }
        }

        return gifts;
    }

    private static GAME_CLIENT_MAIL_RECV_GIFT_ALL_UPDATE_INFO UpdateInfo(MailClaim claim, uint mailType)
    {
        var update = new GAME_CLIENT_MAIL_RECV_GIFT_ALL_UPDATE_INFO { IsEnd = true, MailType = mailType };
        update.CharacterCost.AddRange(claim.Balances);
        update.InvenItem.AddRange(claim.Items.Select(InventoryService.View));

        return update;
    }
}
