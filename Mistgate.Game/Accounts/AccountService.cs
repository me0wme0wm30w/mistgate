using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Accounts;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Accounts;

/// <summary>Account lookup/creation. Private server policy: any identity is accepted and an account is created on first use.</summary>
public sealed class AccountService(GameDbContext db)
{
    public Task<Account?> FindAsync(long id) => db.Accounts.FirstOrDefaultAsync(a => a.Id == id);

    public Task<Account?> FindByPlayerKeyAsync(string playerKey)
    {
        if (string.IsNullOrEmpty(playerKey))
        {
            return Task.FromResult<Account?>(null);
        }

        return db.Accounts.FirstOrDefaultAsync(a => a.PlayerKey == playerKey);
    }

    /// <summary>Existing account for a login key ("guest:{deviceId}", "{channel}:{token}"), or null.</summary>
    public Task<Account?> FindByLoginAsync(string login) => db.Accounts.FirstOrDefaultAsync(a => a.Login == login);

    public async Task<(Account Account, bool Created)> GetOrCreateAsync(string login)
    {
        var existing = await FindByLoginAsync(login);
        if (existing is not null)
        {
            return (existing, false);
        }

        var account = new Account { Login = login, PlayerKey = NewPlayerKey() };
        db.Accounts.Add(account);
        await db.SaveChangesAsync();

        return (account, true);
    }

    /// <summary>Make sure the account behind an id the client presents exists (e.g. auth key issued before a DB reset).</summary>
    public async Task<Account> EnsureAsync(long id)
    {
        var existing = await FindAsync(id);
        if (existing is not null)
        {
            return existing;
        }

        var account = new Account { Id = id, Login = $"recovered:{id}", PlayerKey = NewPlayerKey() };
        db.Accounts.Add(account);
        await db.SaveChangesAsync();

        return account;
    }

    public async Task TouchLoginAsync(Account account)
    {
        account.LastLoginAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
    }

    /// <summary>The answer to a login of a banned account (AUTH_ACCOUNT_BLOCK), 0 = let it in.</summary>
    public static int LoginRefusal(Account account) =>
        IsBanned(account, DateTime.UtcNow) ? (int)PacketError.AuthAccountBlock : 0;

    public static bool IsBanned(Account account, DateTime utcNow) => account.BannedUntil is { } until && until > utcNow;

    private static string NewPlayerKey() => Guid.NewGuid().ToString("N");
}
