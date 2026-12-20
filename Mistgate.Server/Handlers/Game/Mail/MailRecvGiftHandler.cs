using Mistgate.Domain.Mail;
using Mistgate.Game.Items;
using Mistgate.Game.Mail;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Mail;

/// <summary>
/// CLIENT_GAME_MAIL_RECV_GIFT -> grants one mail's attachments; MAIL_RECV_GIFT_ALL_GIFT_INFO {what was received} +
/// _UPDATE_INFO {new balances / items}.
/// </summary>
[Packet(PacketType.ClientGameMailRecvGift)]
public sealed class MailRecvGiftHandler(MailService mail) : PacketHandler<CLIENT_GAME_MAIL_RECV_GIFT>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_MAIL_RECV_GIFT req)
    {
        if (ctx.Session.CharacterId is not { } me) return;

        var message = await mail.FindAsync(me, (long)req.MailUid);
        if (message is null || !message.HasPendingGift)
        {
            ctx.Log.LogInformation("mail {Uid}: nothing to receive", req.MailUid);
            return;
        }

        var claim = await mail.ClaimAsync(me, [message]);

        var mailType = (uint)message.MailType;
        await ctx.SendAsync(PacketType.GameClientMailRecvGiftAllGiftInfo, GiftInfo(claim, mailType));
        await ctx.SendAsync(PacketType.GameClientMailRecvGiftAllUpdateInfo, UpdateInfo(claim, mailType));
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
