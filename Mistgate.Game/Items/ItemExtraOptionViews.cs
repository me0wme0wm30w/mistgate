using System.Globalization;
using Mistgate.Domain.Items;
using Mistgate.Protocol;

namespace Mistgate.Game.Items;

/// <summary>Adds stored extra options (stamps, passives, hole options) to an item view.</summary>
internal static class ItemExtraOptionViews
{
    /// <summary>Stamp options are shown after the regular random options.</summary>
    private const int StampSlotOffset = 100;

    public static void Add(_character_inven_item view, ItemExtraOption extra)
    {
        if (extra.Kind == ItemExtraKind.Stamp)
        {
            view.RandomOptionList.Add(new ItemOptionInfo
            {
                Index = (uint)extra.Value1,
                Type = (uint)extra.Value1,
                Value = (uint)Math.Max(0, extra.Value2),
                Slot = (uint)(StampSlotOffset + extra.Slot),
            });

            return;
        }

        if (extra.Kind == ItemExtraKind.Passive)
        {
            view.RandomPassiveList.Add(new RandomPassiveInfo
            {
                Slot = (uint)extra.Slot,
                Id = (uint)extra.Value1,
                Level = (uint)extra.Value2,
            });

            return;
        }

        var hole = new ItemHoleOptionInfo { HoleSlot = (uint)extra.Slot, MainHoleOptionIndex = (uint)extra.Value1 };
        var subOptions = extra.SubValues
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(value => uint.Parse(value, CultureInfo.InvariantCulture));

        hole.SubHoleOptionIndex.AddRange(subOptions);
        view.HoleOptionList.Add(hole);
    }
}
