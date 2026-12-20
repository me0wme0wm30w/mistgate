using Mistgate.Domain.Items;
using Mistgate.Domain.Mail;
using Mistgate.Protocol;

namespace Mistgate.Game.Mail;

/// <summary>What a gift collection handed out (MailService.ClaimAsync), for the receive-all-gifts replies.</summary>
public sealed record MailClaim(
    List<MailAttachment> Gifts,
    List<_cost_info> Balances,
    List<InventoryItem> Items,
    List<long> MailIds);
