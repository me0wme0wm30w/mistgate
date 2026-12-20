namespace Mistgate.Domain.Mail;

/// <summary>A mail in a character's mailbox (_mail_data). System mails have SenderId = null.</summary>
public sealed class MailMessage
{
    public long Id { get; set; }
    public long ReceiverId { get; set; }
    public long? SenderId { get; set; }
    public string SenderName { get; set; } = "";
    public string ReceiverName { get; set; } = "";

    public int MailType { get; set; }
    public string Title { get; set; } = "";
    public string SubTitle { get; set; } = "";
    public string Contents { get; set; } = "";

    /// <summary>Localised STRING_MAIL ids for system mails (0 = use the literal text).</summary>
    public int TitleIdx { get; set; }

    public int SubTitleIdx { get; set; }
    public int ContentsIdx { get; set; }

    /// <summary>Name a bounty mail is about (the hunted target), shown in its text.</summary>
    public string WantedName { get; set; } = "";

    public DateTime SentAt { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAt { get; set; } = DateTime.UtcNow.AddDays(30);
    public bool IsRead { get; set; }

    /// <summary>Attachments already collected.</summary>
    public bool GiftReceived { get; set; }

    public List<MailAttachment> Attachments { get; set; } = [];

    public bool HasPendingGift => !GiftReceived && Attachments.Count > 0;
}
