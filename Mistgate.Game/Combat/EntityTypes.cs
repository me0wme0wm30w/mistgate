namespace Mistgate.Game.Combat;

/// <summary>
/// Entity type on the wire (entity_type / target_type / attacker_type / appearNpc.type / change_info.type):
/// 1 PC, 2 NPC/monster (the client ignores APPEAR_NPC entries whose type != 2), 3 world object, 5 totem; the client
/// ignores 4.
/// </summary>
public static class EntityTypes
{
    public const int User = 1;

    /// <summary>NPCs and monsters alike.</summary>
    public const int Monster = 2;

    public const int Object = 3;
    public const int Totem = 5;
}
