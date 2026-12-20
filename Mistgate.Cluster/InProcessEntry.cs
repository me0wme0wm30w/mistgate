namespace Mistgate.Cluster;

/// <summary>One value of <see cref="InProcessCluster"/> with its absolute expiry (null = none).</summary>
public sealed record InProcessEntry(string Value, DateTimeOffset? ExpiresAt)
{
    public bool Alive(DateTimeOffset now) => ExpiresAt is not { } at || at > now;
}
