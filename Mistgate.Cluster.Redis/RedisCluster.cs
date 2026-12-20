using StackExchange.Redis;

namespace Mistgate.Cluster.Redis;

/// <summary>
/// <see cref="IClusterBus"/> and <see cref="IClusterStore"/> on one Redis connection: pub/sub channels for the bus,
/// strings with expiry for the store (SET NX PX for leases, the multiplexer's lock helpers for compare-and-extend /
/// compare-and-delete, GETDEL for one-shot tokens: Redis 6.2+), hashes for the node table. Every name is prefixed
/// (<see cref="RedisNames"/>).
/// </summary>
public sealed class RedisCluster(IConnectionMultiplexer redis, RedisNames names)
    : IClusterBus, IClusterStore, IDisposable
{
    private IDatabase Db => redis.GetDatabase();

    public static RedisCluster Connect(string configuration, string prefix)
    {
        return new RedisCluster(ConnectionMultiplexer.Connect(configuration), new RedisNames(prefix));
    }

    // ---------------------------------------------------------------- bus

    public Task PublishAsync(string channel, byte[] payload)
    {
        var name = RedisChannel.Literal(names.Channel(channel));

        return redis.GetSubscriber().PublishAsync(name, payload);
    }

    public IDisposable Subscribe(string channel, Func<byte[], Task> handler)
    {
        var name = RedisChannel.Literal(names.Channel(channel));
        var queue = redis.GetSubscriber().Subscribe(name);

        queue.OnMessage(message => (byte[]?)message.Message is { } payload ? handler(payload) : Task.CompletedTask);

        return new RedisSubscription(queue);
    }

    // ---------------------------------------------------------------- strings

    public async Task<string?> GetAsync(string key) => await Db.StringGetAsync(names.Key(key));

    public async Task<string?[]> GetManyAsync(IReadOnlyList<string> keys)
    {
        if (keys.Count == 0)
        {
            return [];
        }

        var redisKeys = keys.Select(key => (RedisKey)names.Key(key)).ToArray();
        var values = await Db.StringGetAsync(redisKeys);

        return values.Select(value => (string?)value).ToArray();
    }

    public Task SetAsync(string key, string value, TimeSpan? ttl = null)
    {
        return ttl is { } expiry
            ? Db.StringSetAsync(names.Key(key), value, expiry)
            : Db.StringSetAsync(names.Key(key), value);
    }

    public Task<bool> SetIfAbsentAsync(string key, string value, TimeSpan ttl)
    {
        return Db.StringSetAsync(names.Key(key), value, ttl, When.NotExists);
    }

    public Task<bool> ExtendIfMatchAsync(string key, string value, TimeSpan ttl)
    {
        return Db.LockExtendAsync(names.Key(key), value, ttl);
    }

    public Task<bool> ReleaseIfMatchAsync(string key, string value) => Db.LockReleaseAsync(names.Key(key), value);

    public async Task<string?> TakeAsync(string key) => await Db.StringGetDeleteAsync(names.Key(key));

    public Task<bool> DeleteAsync(string key) => Db.KeyDeleteAsync(names.Key(key));

    // ---------------------------------------------------------------- hashes

    public Task HashSetAsync(string key, string field, string value) => Db.HashSetAsync(names.Key(key), field, value);

    public async Task<Dictionary<string, string>> HashGetAllAsync(string key)
    {
        var entries = await Db.HashGetAllAsync(names.Key(key));

        return entries.ToDictionary(entry => entry.Name.ToString(), entry => entry.Value.ToString());
    }

    public Task<bool> HashDeleteAsync(string key, string field) => Db.HashDeleteAsync(names.Key(key), field);

    public void Dispose() => redis.Dispose();
}
