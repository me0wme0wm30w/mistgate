using Microsoft.Extensions.Time.Testing;
using Mistgate.Cluster;
using Mistgate.Game.Cluster;
using Xunit;

namespace Mistgate.Server.Tests.Cluster;

/// <summary>
/// The shared wait for a cluster lock / lease (trade lock, migration lock, hosting leases) on the in-process store with
/// a
/// fake clock: immediate take, take after retries, deadline, cancellation, and errors not retried.
/// </summary>
public sealed class ClusterLockWaitTests
{
    private const string Key = "lock:test";

    private static readonly TimeSpan Poll = TimeSpan.FromSeconds(1);

    private readonly FakeTimeProvider _time = new();
    private readonly InProcessCluster _store;

    public ClusterLockWaitTests()
    {
        _store = new InProcessCluster(_time);
    }

    [Fact]
    public async Task A_free_lock_is_taken_at_once()
    {
        var start = _time.GetUtcNow();
        var until = start + TimeSpan.FromSeconds(5);

        var taken = await ClusterLockWait.AcquireAsync(_store, Key, "me", TimeSpan.FromMinutes(1), Poll, until, _time);

        Assert.True(taken);
        Assert.Equal("me", await _store.GetAsync(Key));
        Assert.Equal(start, _time.GetUtcNow());
    }

    [Fact]
    public async Task A_held_lock_is_taken_once_it_expires()
    {
        await _store.SetIfAbsentAsync(Key, "other", TimeSpan.FromSeconds(3));
        var attempts = 0;

        Task<bool> TryTakeAsync()
        {
            attempts++;
            return _store.SetIfAbsentAsync(Key, "me", TimeSpan.FromMinutes(1));
        }

        var wait = ClusterLockWait.UntilAsync(TryTakeAsync, Poll, until: null, _time);
        var taken = await DriveAsync(wait);

        Assert.True(taken);
        Assert.True(attempts > 1);
        Assert.Equal("me", await _store.GetAsync(Key));
    }

    [Fact]
    public async Task A_lock_still_held_at_the_deadline_is_not_taken()
    {
        await _store.SetIfAbsentAsync(Key, "other", TimeSpan.FromHours(1));
        var until = _time.GetUtcNow() + TimeSpan.FromSeconds(5);

        var wait = ClusterLockWait.AcquireAsync(_store, Key, "me", TimeSpan.FromMinutes(1), Poll, until, _time);
        var taken = await DriveAsync(wait);

        Assert.False(taken);
        Assert.True(_time.GetUtcNow() >= until);
        Assert.Equal("other", await _store.GetAsync(Key));
    }

    [Fact]
    public async Task The_deadline_is_checked_after_a_failed_attempt()
    {
        await _store.SetIfAbsentAsync(Key, "other", TimeSpan.FromHours(1));
        var attempts = 0;

        Task<bool> TryTakeAsync()
        {
            attempts++;
            return _store.SetIfAbsentAsync(Key, "me", TimeSpan.FromMinutes(1));
        }

        var taken = await ClusterLockWait.UntilAsync(TryTakeAsync, Poll, _time.GetUtcNow(), _time);

        Assert.False(taken);
        Assert.Equal(1, attempts);
    }

    [Fact]
    public async Task A_cancelled_wait_stops()
    {
        await _store.SetIfAbsentAsync(Key, "other", TimeSpan.FromHours(1));
        using var cancellation = new CancellationTokenSource();

        var wait = ClusterLockWait.AcquireAsync(
            _store,
            Key,
            "me",
            TimeSpan.FromMinutes(1),
            Poll,
            until: null,
            _time,
            cancellation.Token);
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => wait);
        Assert.Equal("other", await _store.GetAsync(Key));
    }

    [Fact]
    public async Task An_attempt_that_throws_is_not_retried()
    {
        var attempts = 0;

        Task<bool> FailingAttemptAsync()
        {
            attempts++;
            throw new InvalidOperationException("store down");
        }

        var wait = ClusterLockWait.UntilAsync(FailingAttemptAsync, Poll, until: null, _time);

        await Assert.ThrowsAsync<InvalidOperationException>(() => wait);
        Assert.Equal(1, attempts);
    }

    /// <summary>
    /// Move the fake clock one poll at a time until the wait ends. The real-time limit only bounds a broken wait (it
    /// fails instead of hanging); a slow machine just takes more steps.
    /// </summary>
    private async Task<bool> DriveAsync(Task<bool> wait)
    {
        var giveUpAt = DateTime.UtcNow + TimeSpan.FromSeconds(30);
        while (!wait.IsCompleted && DateTime.UtcNow < giveUpAt)
        {
            _time.Advance(Poll);
            await Task.WhenAny(wait, Task.Delay(5));
        }

        Assert.True(wait.IsCompleted, "the wait did not end");

        return await wait;
    }
}
