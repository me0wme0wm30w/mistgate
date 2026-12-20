namespace Mistgate.Cluster;

/// <summary>
/// Key/value state shared by the nodes of a cluster (Redis strings and hashes). Values are strings (JSON from
/// <see cref="ClusterCodec"/>); a TTL makes an entry vanish when its owner stops refreshing it. Leases are built from
/// <see cref="SetIfAbsentAsync"/>, <see cref="ExtendIfMatchAsync"/> and <see cref="ReleaseIfMatchAsync"/>.
/// </summary>
public interface IClusterStore
{
    Task<string?> GetAsync(string key);

    /// <summary>Several keys at once (null for a missing key), in the order asked.</summary>
    Task<string?[]> GetManyAsync(IReadOnlyList<string> keys);

    /// <summary>Set (overwrite) a value; null <paramref name="ttl"/> = no expiry.</summary>
    Task SetAsync(string key, string value, TimeSpan? ttl = null);

    /// <summary>Set only when the key does not exist. True = this call created it.</summary>
    Task<bool> SetIfAbsentAsync(string key, string value, TimeSpan ttl);

    /// <summary>
    /// Reset the TTL when the key still holds <paramref name="value"/>. False = gone or owned by someone else.
    /// </summary>
    Task<bool> ExtendIfMatchAsync(string key, string value, TimeSpan ttl);

    /// <summary>Delete the key when it still holds <paramref name="value"/>.</summary>
    Task<bool> ReleaseIfMatchAsync(string key, string value);

    /// <summary>Atomically read and delete (one-shot tokens). Null = missing.</summary>
    Task<string?> TakeAsync(string key);

    Task<bool> DeleteAsync(string key);

    Task HashSetAsync(string key, string field, string value);

    Task<Dictionary<string, string>> HashGetAllAsync(string key);

    Task<bool> HashDeleteAsync(string key, string field);
}
