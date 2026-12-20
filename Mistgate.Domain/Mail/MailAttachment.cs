namespace Mistgate.Domain.Mail;

/// <summary>Item or currency attached to a mail, granted on CLIENT_GAME_MAIL_RECV_GIFT.</summary>
public sealed class MailAttachment
{
    public long Id { get; set; }
    public long MailId { get; set; }
    public MailAttachmentKind Kind { get; set; }

    /// <summary>ItemId for items, CostSubType for currencies.</summary>
    public int Index { get; set; }

    public long Count { get; set; } = 1;
    public int SmeltingLevel { get; set; }
}
