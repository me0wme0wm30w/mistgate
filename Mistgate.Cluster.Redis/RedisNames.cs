namespace Mistgate.Cluster.Redis;

/// <summary>How cluster keys and channels map onto Redis names: everything under one configurable prefix.</summary>
public sealed class RedisNames(string prefix)
{
    public string Prefix { get; } = prefix ?? "";

    public string Key(string key) => Prefix + key;

    public string Channel(string channel) => Prefix + "bus:" + channel;
}
