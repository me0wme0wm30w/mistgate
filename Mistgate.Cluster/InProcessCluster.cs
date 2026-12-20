using System.Collections.Concurrent;

namespace Mistgate.Cluster;

/// <summary>
/// Bus and store in this process: the default of a single node (no Redis needed; shared state is plain memory, exactly
/// like before clustering), and the "shared hub" of the multi-node tests (several node service graphs given the same
/// instance behave like nodes on one Redis). Publishing awaits every subscriber in turn, so a test sees the effects of a
/// message when PublishAsync returns. Expired entries are dropped lazily (on access) and by a sweep every
/// <see cref="SweepEvery"/> writes.
/// </summary>
public sealed class InProcessCluster(TimeProvider? clock = null) : IClusterBus, IClusterStore
{
    public const int SweepEvery = 256;

    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private readonly ConcurrentDictionary<string, InProcessEntry> _values = new();
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, string>> _hashes = new();
    private readonly List<InProcessSubscription> _subscriptions = [];
    private readonly object _sync = new();
    private int _writes;

    private DateTimeOffset Now => _clock.GetUtcNow();

    // ---------------------------------------------------------------- bus

    public async Task PublishAsync(string channel, byte[] payload)
    {
        InProcessSubscription[] targets;
        lock (_sync)
        {
            targets = _subscriptions.Where(subscription => subscription.Channel == channel).ToArray();
        }

        foreach (var subscription in targets)
        {
            await subscription.Handler(payload);
        }
    }

    public IDisposable Subscribe(string channel, Func<byte[], Task> handler)
    {
        var subscription = new InProcessSubscription(channel, handler, Remove);
        lock (_sync)
        {
            _subscriptions.Add(subscription);
        }

        return subscription;
    }

    private void Remove(InProcessSubscription subscription)
    {
        lock (_sync)
        {
            _subscriptions.Remove(subscription);
        }
    }

    // ---------------------------------------------------------------- strings

    public Task<string?> GetAsync(string key) => Task.FromResult(Read(key));

    public Task<string?[]> GetManyAsync(IReadOnlyList<string> keys) => Task.FromResult(keys.Select(Read).ToArray());

    public Task SetAsync(string key, string value, TimeSpan? ttl = null)
    {
        _values[key] = Entry(value, ttl);
        Written();

        return Task.CompletedTask;
    }

    public Task<bool> SetIfAbsentAsync(string key, string value, TimeSpan ttl)
    {
        bool created;
        lock (_sync)
        {
            created = Read(key) is null;
            if (created)
            {
                _values[key] = Entry(value, ttl);
            }
        }

        Written();

        return Task.FromResult(created);
    }

    public Task<bool> ExtendIfMatchAsync(string key, string value, TimeSpan ttl)
    {
        lock (_sync)
        {
            if (Read(key) != value)
            {
                return Task.FromResult(false);
            }

            _values[key] = Entry(value, ttl);

            return Task.FromResult(true);
        }
    }

    public Task<bool> ReleaseIfMatchAsync(string key, string value)
    {
        lock (_sync)
        {
            var released = Read(key) == value && _values.TryRemove(key, out _);

            return Task.FromResult(released);
        }
    }

    public Task<string?> TakeAsync(string key)
    {
        lock (_sync)
        {
            var taken = _values.TryRemove(key, out var entry) && entry.Alive(Now) ? entry.Value : null;

            return Task.FromResult(taken);
        }
    }

    public Task<bool> DeleteAsync(string key) => Task.FromResult(_values.TryRemove(key, out _));

    // ---------------------------------------------------------------- hashes

    public Task HashSetAsync(string key, string field, string value)
    {
        var hash = _hashes.GetOrAdd(key, _ => new ConcurrentDictionary<string, string>());
        hash[field] = value;

        return Task.CompletedTask;
    }

    public Task<Dictionary<string, string>> HashGetAllAsync(string key)
    {
        var copy = _hashes.TryGetValue(key, out var hash)
            ? new Dictionary<string, string>(hash)
            : new Dictionary<string, string>();

        return Task.FromResult(copy);
    }

    public Task<bool> HashDeleteAsync(string key, string field)
    {
        return Task.FromResult(_hashes.TryGetValue(key, out var hash) && hash.TryRemove(field, out _));
    }

    // ---------------------------------------------------------------- expiry

    private InProcessEntry Entry(string value, TimeSpan? ttl)
    {
        DateTimeOffset? expiresAt = ttl is { } lifetime ? Now + lifetime : null;

        return new InProcessEntry(value, expiresAt);
    }

    private string? Read(string key)
    {
        if (!_values.TryGetValue(key, out var entry))
        {
            return null;
        }

        if (entry.Alive(Now))
        {
            return entry.Value;
        }

        _values.TryRemove(new KeyValuePair<string, InProcessEntry>(key, entry));

        return null;
    }

    private void Written()
    {
        if (Interlocked.Increment(ref _writes) % SweepEvery != 0)
        {
            return;
        }

        var now = Now;
        foreach (var (key, entry) in _values)
        {
            if (!entry.Alive(now))
            {
                _values.TryRemove(new KeyValuePair<string, InProcessEntry>(key, entry));
            }
        }
    }
}
