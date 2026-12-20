using System.Collections.Concurrent;
using Mistgate.Protocol;

namespace Mistgate.Game.Objects;

/// <summary>One placed proud-item showcase object.</summary>
public sealed class ProudItemShowcase
{
    public required long Uid { get; init; }

    public required long OwnerId { get; init; }

    public required string OwnerName { get; init; }

    public required long ZoneUid { get; init; }

    public required _vector3 Position { get; init; }

    public required _character_inven_item Item { get; init; }

    public DateTime DespawnAt { get; init; } = DateTime.UtcNow + ProudItemRegistry.Lifetime;

    public ConcurrentDictionary<long, bool> Wonders { get; } = new();
}
