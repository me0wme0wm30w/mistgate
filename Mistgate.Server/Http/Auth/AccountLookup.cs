using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Accounts;
using Mistgate.Persistence;

namespace Mistgate.Server.Http.Auth;

/// <summary>Shared lookup: account settings requests identify the account by PlayerKey.</summary>
internal static class AccountLookup
{
    public static Task<Account?> ByKeyAsync(GameDbContext db, string key)
    {
        if (string.IsNullOrEmpty(key))
        {
            return Task.FromResult<Account?>(null);
        }

        return db.Accounts.FirstOrDefaultAsync(account => account.PlayerKey == key);
    }
}
