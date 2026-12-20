using System.Data;
using System.Data.Common;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Mistgate.Admin.Audit;
using Mistgate.Admin.Outcomes;
using Mistgate.Domain.Admin;
using Mistgate.Persistence;

namespace Mistgate.Admin.Auth;

/// <summary>
/// Owner management of admin accounts: list, create, change role / disable / reset the password, delete. The server
/// always keeps at least one enabled owner, and an owner cannot lock themselves out. Changes and deletions run one at a
/// time in this process and each in a serializable transaction (retried on a serialization failure or deadlock), so two
/// owners demoting or deleting each other at once, on one node or on two, cannot leave no enabled owner: after the
/// change the enabled owners are counted again and a change that left none is rolled back.
/// </summary>
public sealed class AdminAccountService(GameDbContext db, IPasswordHasher<AdminAccount> hasher, AdminAuditService audit)
{
    private const string LastOwnerProblem = "the last enabled owner must stay an enabled owner";

    /// <summary>How often an owner change that lost a race (serialization failure or deadlock) is run again.</summary>
    private const int SerializationAttempts = 3;

    /// <summary>SQLSTATEs of a lost race: serialization failure, deadlock.</summary>
    private static readonly HashSet<string> LostRaceStates = ["40001", "40P01"];

    private static readonly SemaphoreSlim OwnerChanges = new(1, 1);

    private DbSet<AdminAccount> Accounts => db.Set<AdminAccount>();

    public async Task<List<AdminAccountView>> ListAsync()
    {
        var accounts = await Accounts.AsNoTracking().OrderBy(account => account.Username).ToListAsync();

        return accounts.Select(AdminAccountView.From).ToList();
    }

    public async Task<AdminOutcome<AdminAccountView>> CreateAsync(AdminAccountCreateRequest request, string actor)
    {
        var problem = AdminCredentialRules.UsernameProblem(request.Username)
            ?? AdminCredentialRules.PasswordProblem(request.Password)
            ?? (Enum.IsDefined(request.Role) ? null : "unknown role");
        if (problem is not null)
        {
            return AdminOutcome<AdminAccountView>.Invalid(problem);
        }

        if (await Accounts.AnyAsync(account => account.Username == request.Username))
        {
            return AdminOutcome<AdminAccountView>.Conflict("username already taken");
        }

        var created = new AdminAccount { Username = request.Username, Role = request.Role };
        created.PasswordHash = hasher.HashPassword(created, request.Password);
        Accounts.Add(created);
        await db.SaveChangesAsync();

        await audit.WriteAsync(actor, AdminActions.AccountCreate, $"admin:{created.Id}", null, $"{created.Username} {created.Role}");

        return AdminOutcome<AdminAccountView>.Ok(AdminAccountView.From(created));
    }

    public Task<AdminOutcome<AdminAccountView>> UpdateAsync(
        long id,
        AdminAccountUpdateRequest request,
        long actorId,
        string actor) =>
        SerializedAsync(() => SerializableAsync(() => UpdateCoreAsync(id, request, actorId, actor)));

    public Task<AdminOutcome<AdminAccountView>> DeleteAsync(long id, long actorId, string actor) =>
        SerializedAsync(() => SerializableAsync(() => DeleteCoreAsync(id, actorId, actor)));

    private static async Task<T> SerializedAsync<T>(Func<Task<T>> change)
    {
        await OwnerChanges.WaitAsync();
        try
        {
            return await change();
        }
        finally
        {
            OwnerChanges.Release();
        }
    }

    /// <summary>
    /// Run <paramref name="change"/> in a serializable transaction: committed when it succeeds, rolled back when it is
    /// refused, run again from a clean state when the database reports a serialization failure.
    /// </summary>
    private async Task<AdminOutcome<AdminAccountView>> SerializableAsync(Func<Task<AdminOutcome<AdminAccountView>>> change)
    {
        for (var attempt = 1; ; attempt++)
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            try
            {
                var outcome = await change();
                await (outcome.Succeeded ? transaction.CommitAsync() : transaction.RollbackAsync());

                return outcome;
            }
            catch (Exception exception) when (attempt < SerializationAttempts && LostSerializationRace(exception))
            {
                await RollBackQuietlyAsync(transaction);
                db.ChangeTracker.Clear();
            }
        }
    }

    /// <summary>
    /// Roll back what is left of a transaction; a database that already ended it (a failed COMMIT) makes this a no-op.
    /// </summary>
    private static async Task RollBackQuietlyAsync(IDbContextTransaction transaction)
    {
        try
        {
            await transaction.RollbackAsync();
        }
        catch (Exception exception) when (exception is InvalidOperationException or DbException)
        {
            // Already over: nothing to undo.
        }
    }

    private static bool LostSerializationRace(Exception? exception)
    {
        for (; exception is not null; exception = exception.InnerException)
        {
            if (exception is DbException { SqlState: { } state } && LostRaceStates.Contains(state))
            {
                return true;
            }
        }

        return false;
    }

    private async Task<AdminOutcome<AdminAccountView>> UpdateCoreAsync(
        long id,
        AdminAccountUpdateRequest request,
        long actorId,
        string actor)
    {
        if (await Accounts.FirstOrDefaultAsync(account => account.Id == id) is not { } account)
        {
            return AdminOutcome<AdminAccountView>.NotFound("no such admin");
        }

        var before = AdminAccountView.From(account);
        if (await UpdateProblemAsync(account, request, actorId) is { } problem)
        {
            return AdminOutcome<AdminAccountView>.Invalid(problem);
        }

        account.Role = request.Role ?? account.Role;
        account.Disabled = request.Disabled ?? account.Disabled;
        if (request.Password is { } password)
        {
            account.PasswordHash = hasher.HashPassword(account, password);
        }

        account.SecurityStamp = Guid.NewGuid().ToString("N");
        await db.SaveChangesAsync();

        if (await EnabledOwnersAsync() == 0)
        {
            return AdminOutcome<AdminAccountView>.Conflict(LastOwnerProblem);
        }

        var after = AdminAccountView.From(account);
        await audit.WriteAsync(actor, AdminActions.AccountUpdate, $"admin:{id}", Describe(before), Describe(after),
            request.Password is null ? null : "password reset");

        return AdminOutcome<AdminAccountView>.Ok(after);
    }

    private async Task<AdminOutcome<AdminAccountView>> DeleteCoreAsync(long id, long actorId, string actor)
    {
        if (await Accounts.FirstOrDefaultAsync(account => account.Id == id) is not { } account)
        {
            return AdminOutcome<AdminAccountView>.NotFound("no such admin");
        }

        if (id == actorId)
        {
            return AdminOutcome<AdminAccountView>.Conflict("an admin cannot delete their own account");
        }

        if (account is { Role: AdminRole.Owner, Disabled: false } && await EnabledOwnersAsync() <= 1)
        {
            return AdminOutcome<AdminAccountView>.Conflict("the last enabled owner cannot be deleted");
        }

        Accounts.Remove(account);
        await db.SaveChangesAsync();

        if (await EnabledOwnersAsync() == 0)
        {
            return AdminOutcome<AdminAccountView>.Conflict("the last enabled owner cannot be deleted");
        }
        await audit.WriteAsync(actor, AdminActions.AccountDelete, $"admin:{id}", Describe(AdminAccountView.From(account)));

        return AdminOutcome<AdminAccountView>.Ok(AdminAccountView.From(account));
    }

    private async Task<string?> UpdateProblemAsync(AdminAccount account, AdminAccountUpdateRequest request, long actorId)
    {
        if (request.Role is { } role && !Enum.IsDefined(role))
        {
            return "unknown role";
        }

        if (request.Password is { } password && AdminCredentialRules.PasswordProblem(password) is { } problem)
        {
            return problem;
        }

        var losesOwner = account is { Role: AdminRole.Owner, Disabled: false }
            && ((request.Role is { } newRole && newRole != AdminRole.Owner) || request.Disabled == true);

        if (losesOwner && account.Id == actorId)
        {
            return "an owner cannot demote or disable their own account";
        }

        return losesOwner && await EnabledOwnersAsync() <= 1 ? LastOwnerProblem : null;
    }

    private Task<int> EnabledOwnersAsync() =>
        Accounts.CountAsync(account => account.Role == AdminRole.Owner && !account.Disabled);

    private static string Describe(AdminAccountView view) =>
        $"{view.Username} {view.Role}{(view.Disabled ? " disabled" : "")}";
}
