using Mistgate.Cluster;
using Polly;
using Polly.Retry;

namespace Mistgate.Game.Cluster;

/// <summary>
/// Waiting for something only one node may hold (a lock or a lease in the cluster store): try, and while the attempt
/// fails wait a fixed interval and try again, until it succeeds, a deadline passes or the wait is cancelled. The deadline
/// is checked after a failed attempt, so an attempt is never cut short and the last one may start just before it.
/// Exceptions from an attempt are not retried.
/// </summary>
public static class ClusterLockWait
{
    /// <summary>
    /// Run <paramref name="attempt"/> until it returns true (then true). False when an attempt failed at or after
    /// <paramref name="until"/>; null <paramref name="until"/> waits forever.
    /// </summary>
    public static async Task<bool> UntilAsync(
        Func<Task<bool>> attempt,
        TimeSpan poll,
        DateTimeOffset? until,
        TimeProvider? time = null,
        CancellationToken ct = default)
    {
        var clock = time ?? TimeProvider.System;
        var retry = new RetryStrategyOptions<bool>
        {
            ShouldHandle = args => ValueTask.FromResult(ShouldRetry(args.Outcome, until, clock)),
            BackoffType = DelayBackoffType.Constant,
            Delay = poll,
            UseJitter = false,
            MaxRetryAttempts = int.MaxValue,
        };

        var pipeline = new ResiliencePipelineBuilder<bool> { TimeProvider = clock }
            .AddRetry(retry)
            .Build();

        return await pipeline.ExecuteAsync(async _ => await attempt(), ct);
    }

    /// <summary>
    /// Take <paramref name="key"/> in the store for <paramref name="owner"/> (set-if-absent, expiring after
    /// <paramref name="hold"/>), waiting as <see cref="UntilAsync"/>. The caller releases it with
    /// <see cref="IClusterStore.ReleaseIfMatchAsync"/>.
    /// </summary>
    public static Task<bool> AcquireAsync(
        IClusterStore store,
        string key,
        string owner,
        TimeSpan hold,
        TimeSpan poll,
        DateTimeOffset? until,
        TimeProvider? time = null,
        CancellationToken ct = default)
    {
        return UntilAsync(() => store.SetIfAbsentAsync(key, owner, hold), poll, until, time, ct);
    }

    private static bool ShouldRetry(Outcome<bool> outcome, DateTimeOffset? until, TimeProvider clock)
    {
        var failed = outcome.Exception is null && !outcome.Result;
        if (!failed)
        {
            return false;
        }

        return until is null || clock.GetUtcNow() < until;
    }
}
