namespace Mistgate.Game.Items;

/// <summary>
/// What using an effect item does (ItemUseService.KindOf): attach a buff, charge vigor, cure force reflow, extend the
/// bag, add an expedition life or reveal the request quests waiting for the item to be read; None = no server-side effect beyond consuming it.
/// </summary>
public enum ItemUseKind
{
    None,
    Buff,
    Vigor,
    ForceCure,
    BagExtend,
    ExpeditionLife,
    RevealRequest,
}
