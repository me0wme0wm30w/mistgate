namespace Mistgate.Game.Items;

/// <summary>Backpack size rules shared by the inventory packets and the reward / item-use services.</summary>
public static class InventoryCapacity
{
    /// <summary>
    /// Base backpack size: INVENTORY_EXTEND InventoryType 1 InventoryOpenCount (bought slots come on top).
    /// </summary>
    public const int BaseSlots = 150;
}
