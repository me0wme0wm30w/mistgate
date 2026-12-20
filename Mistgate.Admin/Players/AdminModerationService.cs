using Microsoft.EntityFrameworkCore;
using Mistgate.Admin.Audit;
using Mistgate.Admin.Outcomes;
using Mistgate.Game.Accounts;
using Mistgate.Persistence;

namespace Mistgate.Admin.Players;

/// <summary>
/// Player moderation: kick, account ban / unban (a banned account's logins are refused and its online characters are
/// disconnected) and chat mute / unmute. A kick and a ban revoke the account's reconnect keys, so the client cannot
/// resume the session it lost. Every action is written to the audit log.
/// </summary>
public sealed class AdminModerationService(GameDbContext db, PlayerKickService kicks, AdminAuditService audit)
{
    public const int MaxReasonLength = 500;

    /// <summary>A ban without an end lasts until it is lifted.</summary>
    public static readonly DateTime Permanent = new(9999, 12, 31, 0, 0, 0, DateTimeKind.Utc);

    public async Task<AdminOutcome<AdminActionResult>> KickAsync(long characterId, AdminKickRequest request, string actor)
    {
        if (await db.Characters.AsNoTracking().FirstOrDefaultAsync(character => character.Id == characterId) is not { } found)
        {
            return AdminOutcome<AdminActionResult>.NotFound("no such character");
        }

        await RevokeKeysAsync(found.AccountId);
        var kicked = await kicks.KickAsync(found.Id, found.AccountId);
        await audit.WriteAsync(actor, AdminActions.Kick, $"character:{characterId}", details: Clip(request.Reason));

        return AdminOutcome<AdminActionResult>.Ok(new AdminActionResult(kicked ? "kicked" : "not online"));
    }

    public async Task<AdminOutcome<AdminActionResult>> BanAsync(long accountId, AdminBanRequest request, string actor)
    {
        if (request.Minutes is <= 0)
        {
            return AdminOutcome<AdminActionResult>.Invalid("minutes must be positive (or empty for a ban until lifted)");
        }

        var account = await db.Accounts.Include(candidate => candidate.Characters)
            .FirstOrDefaultAsync(candidate => candidate.Id == accountId);
        if (account is null)
        {
            return AdminOutcome<AdminActionResult>.NotFound("no such account");
        }

        var before = account.BannedUntil?.ToString("O");
        account.BannedUntil = request.Minutes is { } minutes ? DateTime.UtcNow.AddMinutes(minutes) : Permanent;
        account.BanReason = Clip(request.Reason);
        account.KeysRevokedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();

        var kicked = 0;
        foreach (var character in account.Characters)
        {
            kicked += await kicks.KickAsync(character.Id, accountId) ? 1 : 0;
        }

        await audit.WriteAsync(actor, AdminActions.Ban, $"account:{accountId}", before,
            account.BannedUntil?.ToString("O"), account.BanReason);

        return AdminOutcome<AdminActionResult>.Ok(new AdminActionResult(kicked > 0 ? "banned and kicked" : "banned"));
    }

    public async Task<AdminOutcome<AdminActionResult>> UnbanAsync(long accountId, string actor)
    {
        if (await db.Accounts.FirstOrDefaultAsync(candidate => candidate.Id == accountId) is not { } account)
        {
            return AdminOutcome<AdminActionResult>.NotFound("no such account");
        }

        var before = account.BannedUntil?.ToString("O");
        account.BannedUntil = null;
        account.BanReason = null;
        await db.SaveChangesAsync();
        await audit.WriteAsync(actor, AdminActions.Unban, $"account:{accountId}", before);

        return AdminOutcome<AdminActionResult>.Ok(new AdminActionResult("unbanned"));
    }

    public async Task<AdminOutcome<AdminActionResult>> MuteAsync(long characterId, AdminMuteRequest request, string actor)
    {
        if (request.Minutes <= 0)
        {
            return AdminOutcome<AdminActionResult>.Invalid("minutes must be positive");
        }

        return await SetMuteAsync(characterId, DateTime.UtcNow.AddMinutes(request.Minutes), Clip(request.Reason), actor);
    }

    public Task<AdminOutcome<AdminActionResult>> UnmuteAsync(long characterId, string actor) =>
        SetMuteAsync(characterId, null, null, actor);

    private async Task<AdminOutcome<AdminActionResult>> SetMuteAsync(
        long characterId,
        DateTime? until,
        string? reason,
        string actor)
    {
        if (await db.Characters.FirstOrDefaultAsync(candidate => candidate.Id == characterId) is not { } character)
        {
            return AdminOutcome<AdminActionResult>.NotFound("no such character");
        }

        var before = character.MutedUntil?.ToString("O");
        character.MutedUntil = until;
        await db.SaveChangesAsync();

        var action = until is null ? AdminActions.Unmute : AdminActions.Mute;
        await audit.WriteAsync(actor, action, $"character:{characterId}", before, until?.ToString("O"), reason);

        return AdminOutcome<AdminActionResult>.Ok(new AdminActionResult(until is null ? "unmuted" : "muted"));
    }

    /// <summary>The account's reconnect keys handed out so far stop working (a kicked client cannot resume).</summary>
    private async Task RevokeKeysAsync(long accountId)
    {
        await db.Accounts
            .Where(account => account.Id == accountId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(account => account.KeysRevokedAt, DateTime.UtcNow));
    }

    private static string? Clip(string? text) =>
        string.IsNullOrWhiteSpace(text) ? null : text.Trim()[..Math.Min(text.Trim().Length, MaxReasonLength)];
}
