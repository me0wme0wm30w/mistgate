namespace Mistgate.Admin.Components.Pages.Players;

/// <summary>An attachment of a gift mail being written: an item (ITEM id, count) or a currency (cost sub type, amount).</summary>
public sealed class MailAttachmentDraft
{
    public bool IsCurrency { get; init; }

    public int Id { get; init; }

    public string Name { get; init; } = "";

    public long Amount { get; set; } = 1;
}
