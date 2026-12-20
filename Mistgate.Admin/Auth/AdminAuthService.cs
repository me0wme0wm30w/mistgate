using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Mistgate.Admin.Audit;
using Mistgate.Admin.Outcomes;
using Mistgate.Admin.Security;
using Mistgate.Domain.Admin;
using Mistgate.Persistence;

namespace Mistgate.Admin.Auth;

/// <summary>
/// Admin sign-in: the first-run setup (one-time token -> first owner), password checks (ASP.NET Core Identity's
/// password hasher; hashes are upgraded when the hasher asks for it) and password changes. Creating the session cookie
/// is the caller's part (the API signs in with the principal of the returned account).
/// </summary>
public sealed class AdminAuthService(
    GameDbContext db,
    IPasswordHasher<AdminAccount> hasher,
    AdminSetupToken setupToken,
    AdminAuditService audit)
{
    private DbSet<AdminAccount> Accounts => db.Set<AdminAccount>();

    /// <summary>No admin account exists yet: the panel offers the first-run setup.</summary>
    public async Task<bool> SetupRequiredAsync() => !await Accounts.AnyAsync();

    public async Task<AdminOutcome<AdminAccount>> SetupAsync(AdminSetupRequest request)
    {
        if (!await SetupRequiredAsync())
        {
            return AdminOutcome<AdminAccount>.Conflict("setup is already done");
        }

        if (!setupToken.Matches(request.Token))
        {
            return AdminOutcome<AdminAccount>.Fail(AdminFailure.Unauthorized, "wrong setup token");
        }

        var problem = AdminCredentialRules.UsernameProblem(request.Username)
            ?? AdminCredentialRules.PasswordProblem(request.Password);
        if (problem is not null)
        {
            return AdminOutcome<AdminAccount>.Invalid(problem);
        }

        var account = new AdminAccount { Username = request.Username, Role = AdminRole.Owner };
        account.PasswordHash = hasher.HashPassword(account, request.Password);
        Accounts.Add(account);
        await db.SaveChangesAsync();

        setupToken.Consume();
        await audit.WriteAsync(account.Username, AdminActions.Setup, $"admin:{account.Id}");

        return AdminOutcome<AdminAccount>.Ok(account);
    }

    /// <summary>
    /// The account when the credentials are right and it is enabled. A username no account could have is refused
    /// without a lookup.
    /// </summary>
    public async Task<AdminOutcome<AdminAccount>> SignInAsync(AdminLoginRequest request)
    {
        var account = AdminCredentialRules.UsernameProblem(request.Username) is null
            ? await Accounts.FirstOrDefaultAsync(candidate => candidate.Username == request.Username)
            : null;
        var verdict = account is null || string.IsNullOrEmpty(request.Password)
            ? PasswordVerificationResult.Failed
            : hasher.VerifyHashedPassword(account, account.PasswordHash, request.Password);

        if (account is null || account.Disabled || verdict == PasswordVerificationResult.Failed)
        {
            await audit.WriteAsync(request.Username ?? "", AdminActions.LoginFailed, $"admin:{request.Username}");
            return AdminOutcome<AdminAccount>.Fail(AdminFailure.Unauthorized, "wrong username or password");
        }

        if (verdict == PasswordVerificationResult.SuccessRehashNeeded)
        {
            account.PasswordHash = hasher.HashPassword(account, request.Password);
        }

        account.LastLoginAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        await audit.WriteAsync(account.Username, AdminActions.Login, $"admin:{account.Id}");

        return AdminOutcome<AdminAccount>.Ok(account);
    }

    /// <summary>Change the signed-in admin's password; its other sessions end.</summary>
    public async Task<AdminOutcome<AdminAccount>> ChangePasswordAsync(long accountId, AdminPasswordRequest request)
    {
        if (await Accounts.FirstOrDefaultAsync(candidate => candidate.Id == accountId) is not { } account)
        {
            return AdminOutcome<AdminAccount>.NotFound("no such admin");
        }

        if (hasher.VerifyHashedPassword(account, account.PasswordHash, request.CurrentPassword ?? "")
            == PasswordVerificationResult.Failed)
        {
            return AdminOutcome<AdminAccount>.Fail(AdminFailure.Unauthorized, "wrong current password");
        }

        if (AdminCredentialRules.PasswordProblem(request.NewPassword) is { } problem)
        {
            return AdminOutcome<AdminAccount>.Invalid(problem);
        }

        account.PasswordHash = hasher.HashPassword(account, request.NewPassword);
        account.SecurityStamp = Guid.NewGuid().ToString("N");
        await db.SaveChangesAsync();
        await audit.WriteAsync(account.Username, AdminActions.PasswordChange, $"admin:{account.Id}");

        return AdminOutcome<AdminAccount>.Ok(account);
    }

    public Task<AdminAccount?> FindAsync(long accountId) =>
        Accounts.AsNoTracking().FirstOrDefaultAsync(candidate => candidate.Id == accountId);
}
