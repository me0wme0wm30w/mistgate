using Mistgate.Domain.Items;

namespace Mistgate.Game.Items.Enhancement;

/// <summary>What <see cref="SmeltingService.SmeltAsync"/> did.</summary>
public sealed record SmeltResult(int Result, SmeltOutcome Outcome, InventoryItem? Item, bool Broken);
