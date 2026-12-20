namespace Mistgate.Domain.Mail;

public enum MailAttachmentKind
{
    /// <summary>An ITEM table entry (Index = ItemId).</summary>
    Item = 0,

    /// <summary>A currency (Index = CostSubType).</summary>
    Currency = 1,
}
