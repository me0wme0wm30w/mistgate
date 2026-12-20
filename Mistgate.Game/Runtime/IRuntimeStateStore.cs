using Mistgate.Domain.Runtime;

namespace Mistgate.Game.Runtime;

/// <summary>Where runtime state snapshots are kept between runs (<see cref="DatabaseRuntimeStateStore"/>).</summary>
public interface IRuntimeStateStore
{
    /// <summary>Write the records, replacing any saved under the same keys.</summary>
    Task SaveAsync(IReadOnlyCollection<RuntimeStateRecord> records);

    /// <summary>Every saved record whose key starts with <paramref name="keyPrefix"/>.</summary>
    Task<IReadOnlyList<RuntimeStateRecord>> LoadAsync(string keyPrefix);
}
