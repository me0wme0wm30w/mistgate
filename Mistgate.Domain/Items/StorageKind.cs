namespace Mistgate.Domain.Items;

/// <summary>Which storage a <see cref="StorageItem"/> lives in.</summary>
public enum StorageKind
{
    /// <summary>NPC warehouse (CLIENT_GAME_ITEM_STORAGE_*).</summary>
    Warehouse = 1,

    /// <summary>XDRACO storage (CLIENT_GAME_ITEM_XDRACO_STORAGE_*).</summary>
    Xdraco = 2,
}
