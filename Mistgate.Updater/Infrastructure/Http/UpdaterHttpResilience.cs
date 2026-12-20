using Microsoft.Extensions.Http.Resilience;
using Mistgate.Config;

namespace Mistgate.Updater.Infrastructure.Http;

/// <summary>
/// The standard resilience pipeline (retry with backoff, per-attempt and total timeout, circuit breaker) sized from the updater
/// settings. It covers each request up to its response headers; bodies are guarded by <see cref="LiveHttpClient"/>'s idle timeout.
/// </summary>
public static class UpdaterHttpResilience
{
    /// <summary>Allowance for the retry backoff on top of the attempts themselves.</summary>
    private static readonly TimeSpan BackoffAllowance = TimeSpan.FromSeconds(30);

    public static void Configure(HttpStandardResilienceOptions options, UpdaterSettings settings)
    {
        var attemptTimeout = TimeSpan.FromSeconds(Math.Max(1, settings.RequestTimeoutSeconds));
        var attempts = Math.Max(2, settings.Attempts);

        options.AttemptTimeout.Timeout = attemptTimeout;
        options.Retry.MaxRetryAttempts = attempts - 1;
        options.TotalRequestTimeout.Timeout = attemptTimeout * attempts + BackoffAllowance;

        // the breaker must sample at least two attempt timeouts
        options.CircuitBreaker.SamplingDuration = attemptTimeout * 2;
    }
}
