using System.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Mistgate.Admin.Audit;
using Mistgate.Admin.Auth;
using Mistgate.Domain.Admin;
using Mistgate.Persistence;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Admin;

/// <summary>
/// Two owners demoting each other at the same moment, in this process or from another node: one change goes through,
/// the other is refused or undone, and an enabled owner always remains.
/// </summary>
public sealed class AdminOwnerRaceTests
{
    private static readonly TimeSpan HoldLimit = TimeSpan.FromSeconds(2);

    [Fact]
    public async Task Owners_demoting_each_other_at_once_leave_an_enabled_owner()
    {
        await using var database = await ScratchDatabase.CreateAsync();
        var (first, second) = await SeedOwnersAsync(database);
        var pause = new SaveChangesPause(HoldLimit);
        await using var slowDb = database.NewContext(pause);
        await using var fastDb = database.NewContext();
        var demote = new AdminAccountUpdateRequest(Role: AdminRole.Viewer);

        var slow = Task.Run(() => Service(slowDb).UpdateAsync(second, demote, first, "first"));
        await pause.Reached.WaitAsync(TimeSpan.FromSeconds(10));

        var fast = Task.Run(() => Service(fastDb).UpdateAsync(first, demote, second, "second"));
        await Task.WhenAny(fast, Task.Delay(TimeSpan.FromMilliseconds(500)));
        pause.Release();
        var outcomes = await Task.WhenAll(slow, fast);

        await using var check = database.NewContext();
        var enabledOwners = await check.Set<AdminAccount>()
            .CountAsync(account => account.Role == AdminRole.Owner && !account.Disabled);
        Assert.Equal(1, enabledOwners);
        Assert.Single(outcomes, outcome => outcome.Succeeded);
    }

    [Fact]
    public async Task A_demotion_racing_another_nodes_demotion_leaves_an_enabled_owner()
    {
        await using var database = await ScratchDatabase.CreateAsync();
        var (first, second) = await SeedOwnersAsync(database);
        var pause = new SaveChangesPause(HoldLimit);
        await using var slowDb = database.NewContext(pause);

        var slow = Task.Run(() => Service(slowDb).UpdateAsync(second, new AdminAccountUpdateRequest(Disabled: true), first, "a"));
        await pause.Reached.WaitAsync(TimeSpan.FromSeconds(10));

        // Another node (the same steps, without this process's lock) disables the first owner meanwhile.
        var otherNode = Task.Run(() => DisableOnAnotherNodeAsync(database, first));
        await Task.WhenAny(otherNode, Task.Delay(TimeSpan.FromMilliseconds(300)));
        pause.Release();
        var outcome = await slow;
        await otherNode;

        await using var check = database.NewContext();
        var enabledOwners = await check.Set<AdminAccount>()
            .CountAsync(account => account.Role == AdminRole.Owner && !account.Disabled);
        Assert.True(outcome.Succeeded);
        Assert.Equal(1, enabledOwners);
    }

    private static async Task DisableOnAnotherNodeAsync(ScratchDatabase database, long ownerId)
    {
        await using var db = database.NewContext();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var owner = await db.Set<AdminAccount>().SingleAsync(account => account.Id == ownerId);
        owner.Disabled = true;
        await db.SaveChangesAsync();

        var left = await db.Set<AdminAccount>().CountAsync(account => account.Role == AdminRole.Owner && !account.Disabled);
        await (left == 0 ? transaction.RollbackAsync() : transaction.CommitAsync());
    }

    [Fact]
    public async Task Owner_changes_run_in_serializable_transactions()
    {
        await using var database = await ScratchDatabase.CreateAsync();
        var (first, second) = await SeedOwnersAsync(database);
        var recorder = new TransactionRecorder();
        await using var db = database.NewContext(recorder);

        var updated = await Service(db).UpdateAsync(second, new AdminAccountUpdateRequest(Role: AdminRole.Viewer), first, "a");
        var deleted = await Service(db).DeleteAsync(second, first, "a");

        Assert.True(updated.Succeeded);
        Assert.True(deleted.Succeeded);
        Assert.Equal([IsolationLevel.Serializable, IsolationLevel.Serializable], recorder.Started);
    }

    [Fact]
    public async Task An_owner_change_that_lost_a_serialization_race_is_retried()
    {
        await using var database = await ScratchDatabase.CreateAsync();
        var (first, second) = await SeedOwnersAsync(database);
        await using var db = database.NewContext(new SerializationFailureOnce());

        var outcome = await Service(db).UpdateAsync(second, new AdminAccountUpdateRequest(Disabled: true), first, "a");

        await using var check = database.NewContext();
        Assert.True(outcome.Succeeded);
        Assert.True((await check.Set<AdminAccount>().SingleAsync(account => account.Id == second)).Disabled);
    }

    [Fact]
    public async Task A_serialization_failure_at_commit_is_retried()
    {
        await using var database = await ScratchDatabase.CreateAsync();
        var (first, second) = await SeedOwnersAsync(database);
        await using var db = database.NewContext(new CommitFailureOnce());

        var outcome = await Service(db).UpdateAsync(second, new AdminAccountUpdateRequest(Disabled: true), first, "a");

        await using var check = database.NewContext();
        Assert.True(outcome.Succeeded);
        Assert.True((await check.Set<AdminAccount>().SingleAsync(account => account.Id == second)).Disabled);
    }

    [Fact]
    public async Task A_deadlock_is_retried()
    {
        await using var database = await ScratchDatabase.CreateAsync();
        var (first, second) = await SeedOwnersAsync(database);
        await using var db = database.NewContext(new SerializationFailureOnce(SerializationFailure.Deadlock));

        var outcome = await Service(db).DeleteAsync(second, first, "a");

        await using var check = database.NewContext();
        Assert.True(outcome.Succeeded);
        Assert.False(await check.Set<AdminAccount>().AnyAsync(account => account.Id == second));
    }

    private static AdminAccountService Service(GameDbContext db) =>
        new(db, new PasswordHasher<AdminAccount>(), new AdminAuditService(db));

    private static async Task<(long First, long Second)> SeedOwnersAsync(ScratchDatabase database)
    {
        await using var db = database.NewContext();
        var first = new AdminAccount { Username = "owner-a", Role = AdminRole.Owner, PasswordHash = "x" };
        var second = new AdminAccount { Username = "owner-b", Role = AdminRole.Owner, PasswordHash = "x" };
        db.Set<AdminAccount>().AddRange(first, second);
        await db.SaveChangesAsync();

        return (first.Id, second.Id);
    }
}
