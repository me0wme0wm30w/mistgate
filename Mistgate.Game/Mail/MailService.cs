using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Characters;
using Mistgate.Domain.Mail;
using Mistgate.Game.Characters;
using Mistgate.Game.Items;
using Mistgate.GameData;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Mail;

/// <summary>
/// Mailbox: player mail (text), system mail with item / currency attachments (<see cref="SendSystemAsync"/> is the
/// entry point for other systems), gift collection and deletion. Online receivers are told about new mail at once.
/// </summary>
public sealed class MailService(GameDbContext db, PresenceService presence, InventoryService inventory, GameTables data)
{
    public const int MaxTitle = 40;
    public const int MaxSubTitle = 60;
    public const int MaxContents = 600;
    public const int MaxMailbox = 300;

    /// <summary>Mail type of player-to-player mail.</summary>
    public const int TypeCharacter = 1;

    /// <summary>Mail type of system / reward mail.</summary>
    public const int TypeSystem = 2;

    private static readonly TimeSpan DefaultSystemMailLifetime = TimeSpan.FromDays(30);

    private DbSet<MailMessage> Mails => db.Set<MailMessage>();

    public static _mail_data View(MailMessage mail, long viewerId)
    {
        var view = new _mail_data
        {
            MailUid = (ulong)mail.Id,
            MailType = (uint)mail.MailType,
            Title = mail.Title,
            SubTitle = mail.SubTitle,
            Contents = mail.Contents,
            ReceiveNickName = mail.ReceiverName,
            SenderNickName = mail.SenderName,
            SendTime = (uint)UnixTime.Seconds(mail.SentAt),
            ExptryTime = (uint)UnixTime.Seconds(mail.ExpiresAt),
            IsRead = mail.IsRead,
            TitleIdx = (uint)mail.TitleIdx,
            SubTitleIdx = (uint)mail.SubTitleIdx,
            ContentsIdx = (uint)mail.ContentsIdx,
            IsSendMail = mail.SenderId == viewerId && mail.ReceiverId != viewerId,
            AttachGetItem = mail.GiftReceived,
            GuildName = "",
            WantedName = mail.WantedName,
            MailArgs = "",
        };

        if (mail.GiftReceived)
        {
            return view;
        }

        foreach (var attachment in mail.Attachments)
        {
            if (attachment.Kind == MailAttachmentKind.Currency)
            {
                view.GiftCost.Add(new _cost_info { CostSubType = attachment.Index, CurrentValue = attachment.Count });
            }
            else
            {
                view.GiftItem.Add(new _simple_item_info
                {
                    Itemindex = attachment.Index,
                    Itemcount = (int)attachment.Count,
                    ItemSmeltingLevel = attachment.SmeltingLevel,
                });
            }
        }

        return view;
    }

    public Task<List<MailMessage>> ListAsync(long me)
    {
        var now = DateTime.UtcNow;

        return Mails
            .Include(mail => mail.Attachments)
            .Where(mail => mail.ReceiverId == me && mail.ExpiresAt > now)
            .OrderByDescending(mail => mail.SentAt)
            .Take(MaxMailbox)
            .ToListAsync();
    }

    public Task<MailMessage?> FindAsync(long me, long mailUid) =>
        Mails
            .Include(mail => mail.Attachments)
            .FirstOrDefaultAsync(mail => mail.Id == mailUid && mail.ReceiverId == me);

    /// <summary>Validate the text fields of a player mail. Returns 0 or a PacketError.</summary>
    public static int Validate(_send_mail_data? mail)
    {
        if (mail is null || string.IsNullOrWhiteSpace(mail.Title))
        {
            return (int)PacketError.MailTitleWrongInputData;
        }

        if (mail.Title.Length > MaxTitle)
        {
            return (int)PacketError.MailTitleLongString;
        }

        if ((mail.SubTitle ?? "").Length > MaxSubTitle)
        {
            return (int)PacketError.MailTitleSubLongString;
        }

        if ((mail.Contents ?? "").Length > MaxContents)
        {
            return (int)PacketError.MailTextLongString;
        }

        return 0;
    }

    /// <summary>
    /// Player mail to one receiver (kept <paramref name="lifetime"/>, default the mail's own).
    /// Returns (0, mail) or (PacketError, null).
    /// </summary>
    public async Task<(int Result, MailMessage? Mail)> SendAsync(
        Character from,
        Character? to,
        _send_mail_data mail,
        TimeSpan? lifetime = null)
    {
        var check = Validate(mail);
        if (check != 0)
        {
            return (check, null);
        }

        if (to is null)
        {
            return ((int)PacketError.MailNotExistsCharacter, null);
        }

        if (to.Id == from.Id)
        {
            return ((int)PacketError.MailSendNotMyself, null);
        }

        var message = new MailMessage
        {
            ReceiverId = to.Id,
            ReceiverName = to.Name,
            SenderId = from.Id,
            SenderName = from.Name,
            MailType = mail.MailType != 0 ? (int)mail.MailType : TypeCharacter,
            Title = mail.Title.Trim(),
            SubTitle = mail.SubTitle ?? "",
            Contents = mail.Contents ?? "",
        };

        if (lifetime is { } life)
        {
            message.ExpiresAt = DateTime.UtcNow + life;
        }

        Mails.Add(message);
        await db.SaveChangesAsync();
        await NotifyAsync(message);

        return (0, message);
    }

    /// <summary>
    /// System mail with optional attachments (items by ItemId, currencies by CostSubType). For any system that rewards by mail.
    /// </summary>
    public async Task<MailMessage> SendSystemAsync(
        long receiverId,
        string title,
        string contents,
        IEnumerable<(int ItemIndex, int Count)>? items = null,
        IEnumerable<(int CostSubType, long Amount)>? costs = null,
        string senderName = "System",
        int titleIdx = 0,
        int contentsIdx = 0,
        int mailType = TypeSystem,
        TimeSpan? lifetime = null,
        int subTitleIdx = 0,
        string subTitle = "",
        string wantedName = "")
    {
        var receiver = await presence.CharacterAsync(receiverId);
        var message = new MailMessage
        {
            ReceiverId = receiverId,
            ReceiverName = receiver?.Name ?? "",
            SenderName = senderName,
            MailType = mailType,
            Title = title,
            Contents = contents,
            TitleIdx = titleIdx,
            ContentsIdx = contentsIdx,
            SubTitleIdx = subTitleIdx,
            SubTitle = subTitle,
            WantedName = wantedName,
            ExpiresAt = DateTime.UtcNow + (lifetime ?? DefaultSystemMailLifetime),
        };

        message.Attachments.AddRange(Attachments(items, costs));

        Mails.Add(message);
        await db.SaveChangesAsync();
        await NotifyAsync(message);

        return message;
    }

    /// <summary>
    /// System mail from a mail preset row: localized title, subtitle and text, its own lifetime, plus attachments.
    /// An unknown preset sends a generic system mail; <paramref name="wantedName"/> fills the bounty presets' target name.
    /// </summary>
    public Task<MailMessage> SendPresetAsync(
        long receiverId,
        CsvRow? preset,
        IEnumerable<(int ItemIndex, int Count)>? items = null,
        IEnumerable<(int CostSubType, long Amount)>? costs = null,
        string wantedName = "")
    {
        var titleId = preset?.Int("MailTitleSId") ?? 0;
        var subTitleId = preset?.Int("MaiSubTitleSId") ?? 0;
        var textId = preset?.Int("MailTextSId") ?? 0;

        var retentionSeconds = preset?.Long("MailRetentionReriod") ?? 0;
        TimeSpan? lifetime = retentionSeconds > 0 ? TimeSpan.FromSeconds(retentionSeconds) : null;

        var title = MailText(titleId);
        if (title.Length == 0)
        {
            title = "System";
        }

        return SendSystemAsync(
            receiverId,
            title,
            MailText(textId),
            items,
            costs,
            titleIdx: titleId,
            contentsIdx: textId,
            lifetime: lifetime,
            subTitleIdx: subTitleId,
            subTitle: MailText(subTitleId),
            wantedName: wantedName);
    }

    /// <summary>System mail by mail preset id.</summary>
    public Task<MailMessage> SendPresetAsync(
        long receiverId,
        int presetId,
        IEnumerable<(int ItemIndex, int Count)>? items = null,
        IEnumerable<(int CostSubType, long Amount)>? costs = null,
        string wantedName = "")
    {
        var preset = data.Table("MAIL_PRESET").Find("MailPresetId", presetId);

        return SendPresetAsync(receiverId, preset, items, costs, wantedName);
    }

    /// <summary>Grant the attachments of <paramref name="mails"/> and mark them collected (all changes saved).</summary>
    public async Task<MailClaim> ClaimAsync(long me, IEnumerable<MailMessage> mails)
    {
        var claim = new MailClaim([], [], [], []);
        var claimable = mails.Where(mail => mail.HasPendingGift && mail.ReceiverId == me);

        foreach (var mail in claimable)
        {
            foreach (var attachment in mail.Attachments)
            {
                await ClaimAttachmentAsync(me, attachment, claim);
                claim.Gifts.Add(attachment);
            }

            mail.GiftReceived = true;
            mail.IsRead = true;
            claim.MailIds.Add(mail.Id);
        }

        await db.SaveChangesAsync();

        return claim;
    }

    /// <summary>Delete mails; mails with uncollected gifts are kept. Returns the deleted uids.</summary>
    public async Task<(List<long> Deleted, bool KeptGift)> DeleteAsync(IEnumerable<MailMessage> mails)
    {
        var requested = mails.ToList();
        var deletable = requested.Where(mail => !mail.HasPendingGift).ToList();

        Mails.RemoveRange(deletable);
        await db.SaveChangesAsync();

        var deletedIds = deletable.Select(mail => mail.Id).ToList();

        return (deletedIds, deletable.Count < requested.Count);
    }

    public Task SaveAsync() => db.SaveChangesAsync();

    /// <summary>Attachments of a system mail: items by ItemId, then currencies by CostSubType (empty ones skipped).</summary>
    private static IEnumerable<MailAttachment> Attachments(
        IEnumerable<(int ItemIndex, int Count)>? items,
        IEnumerable<(int CostSubType, long Amount)>? costs)
    {
        var itemAttachments = (items ?? [])
            .Where(item => item.ItemIndex > 0 && item.Count > 0)
            .Select(item => new MailAttachment
            {
                Kind = MailAttachmentKind.Item,
                Index = item.ItemIndex,
                Count = item.Count,
            });

        var currencyAttachments = (costs ?? [])
            .Where(cost => cost.CostSubType > 0 && cost.Amount > 0)
            .Select(cost => new MailAttachment
            {
                Kind = MailAttachmentKind.Currency,
                Index = cost.CostSubType,
                Count = cost.Amount,
            });

        return itemAttachments.Concat(currencyAttachments);
    }

    private string MailText(int stringId)
    {
        if (stringId <= 0)
        {
            return "";
        }

        return data.Table("STRING_MAIL_ENG").Find("StringId", stringId)?["ENG"] ?? "";
    }

    private Task NotifyAsync(MailMessage message)
    {
        var notice = new GAME_CLIENT_MAIL_NEW { MailData = View(message, message.ReceiverId) };

        return presence.SendAsync(message.ReceiverId, PacketType.GameClientMailNew, notice);
    }

    private async Task ClaimAttachmentAsync(long me, MailAttachment attachment, MailClaim claim)
    {
        if (attachment.Kind == MailAttachmentKind.Currency)
        {
            if (await inventory.AddCurrencyAsync(me, attachment.Index, attachment.Count) is { } balance)
            {
                claim.Balances.RemoveAll(existing => existing.CostSubType == balance.CostSubType);
                claim.Balances.Add(balance);
            }

            return;
        }

        var count = (int)Math.Min(int.MaxValue, attachment.Count);
        var item = await inventory.AddItemAsync(me, attachment.Index, count, acquisitionPath: 0);

        if (attachment.SmeltingLevel > 0)
        {
            item.SmeltingLevel = attachment.SmeltingLevel;
        }

        if (!claim.Items.Contains(item))
        {
            claim.Items.Add(item);
        }
    }
}
