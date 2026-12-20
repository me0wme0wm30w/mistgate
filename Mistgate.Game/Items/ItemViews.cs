using Mistgate.Domain.Items;
using Mistgate.Protocol;

namespace Mistgate.Game.Items;

public static class ItemViews
{
    public static _character_inven_item Item(InventoryItem item)
    {
        return new _character_inven_item
        {
            ItemUid = (ulong)item.Id,
            ItemIndex = (uint)item.ItemIndex,
            SmeltingLevel = (uint)item.SmeltingLevel,
            StackCount = item.StackCount,
            Durability = item.Durability,
            PeriodEndTime = item.PeriodEndTime,
            IsEquip = item.IsEquipped,
            IsLock = item.IsLocked,
            TranceStep = item.TranceStep,
            RefineStep = (uint)item.RefineStep,
            Level = item.Level,
            Exp = item.Exp,
            HoleCount = item.HoleCount,
            LastUsedTime = item.LastUsedTime,
            AcquisitionPath = item.AcquisitionPath,
            AcquisitionPathValue = item.AcquisitionPathValue,
        };
    }
}
