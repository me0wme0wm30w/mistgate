using Mistgate.Domain.Items;

namespace Mistgate.Game.Items.Enhancement;

/// <summary>What <see cref="RandomOptionChangeService.ChangeAsync"/> did: a result code and the candidate options.</summary>
public sealed record RandomOptionChangeResult(int Result, IReadOnlyList<ItemOption> Options);
