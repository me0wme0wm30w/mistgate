namespace Mistgate.Game.World;

/// <summary>Identity of an entity inside a zone for visibility bookkeeping (uids are only unique per entity type).</summary>
public readonly record struct AoiKey(int EntityType, ulong Uid)
{
    public static AoiKey Of(IWorldEntity entity) => new(entity.EntityType, entity.Uid);
}
