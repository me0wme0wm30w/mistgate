using Mistgate.Protocol;

namespace Mistgate.Game.Combat;

/// <summary>The 1-based place of each target in an attack's target list (monsters sent as type 0 count as monsters).</summary>
public static class TargetOrder
{
    public static Dictionary<(int Type, ulong Uid), int> Of(IEnumerable<_attack_target_info> targets)
    {
        var order = new Dictionary<(int Type, ulong Uid), int>();

        foreach (var target in targets)
        {
            order.TryAdd(Key(target.Targettype, target.Targetid), order.Count + 1);
        }

        return order;
    }

    public static (int Type, ulong Uid) Key(int type, ulong uid) => (type == 0 ? EntityTypes.Monster : type, uid);
}
