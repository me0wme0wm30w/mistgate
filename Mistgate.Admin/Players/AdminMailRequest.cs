namespace Mistgate.Admin.Players;

/// <summary>A system mail to a character with optional item and currency attachments (collected from the mailbox).</summary>
public sealed record AdminMailRequest(
    string Title,
    string Message,
    IReadOnlyList<AdminMailItem>? Items = null,
    IReadOnlyList<AdminMailCurrency>? Currencies = null);
