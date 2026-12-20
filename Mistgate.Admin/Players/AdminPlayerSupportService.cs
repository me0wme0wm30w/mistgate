using Microsoft.Extensions.Logging;
using Mistgate.Admin.Audit;
using Mistgate.Admin.Outcomes;
using Mistgate.Game.Characters;
using Mistgate.Game.Items;
using Mistgate.Game.Mail;
using Mistgate.Game.Warp;

namespace Mistgate.Admin.Players;

/// <summary>
/// Player support: gifts by system mail (items and currencies, collected from the mailbox like any system reward) and
/// the move to the safe spot of the character's stage (an online character is warped, an offline one is placed
/// there for its next login). Every action is written to the audit log.
/// </summary>
public sealed class AdminPlayerSupportService(
    CharacterService characters,
    MailService mail,
    ItemOpsService items,
    CharacterContextService contexts,
    WarpService warp,
    AdminAuditService audit,
    ILogger<AdminPlayerSupportService> log)
{
    public const int MaxAttachments = 10;
    public const int MaxItemCount = 9999;
    public const long MaxCurrencyAmount = 1_000_000_000_000;
    public const int MaxTitleLength = 100;
    public const int MaxMessageLength = 1000;
    public const string SenderName = "GM";

    public async Task<AdminOutcome<AdminActionResult>> SendMailAsync(
        long characterId,
        AdminMailRequest request,
        string actor)
    {
        if (await characters.FindAsync(characterId) is null)
        {
            return AdminOutcome<AdminActionResult>.NotFound("no such character");
        }

        var gifts = request.Items ?? [];
        var money = request.Currencies ?? [];
        if (MailProblem(request, gifts, money) is { } problem)
        {
            return AdminOutcome<AdminActionResult>.Invalid(problem);
        }

        var sent = await mail.SendSystemAsync(
            characterId,
            request.Title.Trim(),
            (request.Message ?? "").Trim(),
            gifts.Select(gift => (gift.ItemId, gift.Count)),
            money.Select(currency => (currency.CostSubType, currency.Amount)),
            senderName: SenderName);

        var attachments = string.Join(", ", gifts.Select(gift => $"item {gift.ItemId} x{gift.Count}")
            .Concat(money.Select(currency => $"currency {currency.CostSubType} x{currency.Amount}")));
        await audit.WriteAsync(actor, AdminActions.Mail, $"character:{characterId}", null, request.Title, attachments);

        return AdminOutcome<AdminActionResult>.Ok(new AdminActionResult("mail sent", sent.Id));
    }

    public async Task<AdminOutcome<AdminActionResult>> TeleportToSafetyAsync(long characterId, string actor)
    {
        if (await characters.FindAsync(characterId) is not { } character)
        {
            return AdminOutcome<AdminActionResult>.NotFound("no such character");
        }

        var target = warp.Escape(character.Location.StageId, character.ClassId);
        var details = $"stage {target.StageId} ({target.X:0},{target.Y:0},{target.Z:0})";

        string outcome;
        if (contexts.For(null, characterId, log) is { } ctx)
        {
            var result = await warp.WarpAsync(ctx, target);
            outcome = result == 0 ? "warped" : $"warp refused ({result})";
        }
        else
        {
            await characters.SaveLocationAsync(characterId, target.X, target.Y, target.Z, target.StageId);
            outcome = "placed for the next login";
        }

        await audit.WriteAsync(actor, AdminActions.Teleport, $"character:{characterId}", null, details, outcome);

        return AdminOutcome<AdminActionResult>.Ok(new AdminActionResult(outcome));
    }

    private string? MailProblem(
        AdminMailRequest request,
        IReadOnlyList<AdminMailItem> gifts,
        IReadOnlyList<AdminMailCurrency> money)
    {
        if (string.IsNullOrWhiteSpace(request.Title) || request.Title.Length > MaxTitleLength)
        {
            return $"title must be 1-{MaxTitleLength} characters";
        }

        if ((request.Message ?? "").Length > MaxMessageLength)
        {
            return $"message must be at most {MaxMessageLength} characters";
        }

        if (gifts.Count + money.Count > MaxAttachments)
        {
            return $"at most {MaxAttachments} attachments";
        }

        if (gifts.FirstOrDefault(gift => gift.Count is < 1 or > MaxItemCount || items.Def(gift.ItemId) is null) is { } bad)
        {
            return $"item {bad.ItemId} x{bad.Count}: unknown item or count outside 1-{MaxItemCount}";
        }

        return money.Any(currency => currency.CostSubType <= 0 || currency.Amount is < 1 or > MaxCurrencyAmount)
            ? $"currency attachments need a cost sub type and an amount of 1-{MaxCurrencyAmount}"
            : null;
    }
}
