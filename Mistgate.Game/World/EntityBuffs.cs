using Mistgate.Protocol;

namespace Mistgate.Game.World;

/// <summary>
/// Hook through which APPEAR_USER / APPEAR_NPC carry the active buffs of the entity (buff_list), so observers that see it
/// later still get its buffs. Set by Game.Buffs.BuffRegistry; empty until the buff system is up.
/// </summary>
public static class EntityBuffs
{
    public static Func<AoiKey, IReadOnlyList<_buff_info>>? Provider { get; set; }

    public static IReadOnlyList<_buff_info> For(int entityType, ulong entityUid) =>
        Provider is { } provider ? provider(new AoiKey(entityType, entityUid)) : [];
}
