namespace Mistgate.Domain.Items;

/// <summary>Kind of an <see cref="ItemExtraOption"/>.</summary>
public enum ItemExtraKind
{
    /// <summary>RandomPassiveInfo {slot, id, level}: Value1 = passive id, Value2 = level.</summary>
    Passive = 1,

    /// <summary>
    /// ItemHoleOptionInfo {hole_slot, main, subs}: Value1 = main option index, SubValues = sub indexes.
    /// </summary>
    Hole = 2,

    /// <summary>Stamp option ItemOptionInfo: Value1 = attribute type, Value2 = value.</summary>
    Stamp = 3,
}
