using Mistgate.GameData;

namespace Mistgate.Game.Objects;

/// <summary>
/// The OBJECT row of a gather/world object: ObjectGatherType (1 plant, 2 ore, 3 chest, 4 energy = meditation spot,
/// 5 darksteel), CollectMethod (2 = shared node with CollectCountMin..Max uses, 1 = one use), CastingTime (s),
/// InteractionRange (cm), DropItemId (DROP_ITEM roll per use) / FixedDropItemId (item per use), ObjectGrade.
/// </summary>
public sealed record WorldObjectDef(
    int ObjectId,
    int GatherType,
    int ObjectType,
    int CollectMethod,
    int UsesMin,
    int UsesMax,
    float CastingSeconds,
    float InteractionRange,
    int DropItemId,
    int FixedDropItemId,
    int Grade,
    CsvRow Row)
{
    public const int Plant = 1, Ore = 2, Chest = 3, Energy = 4, Darksteel = 5;

    private const float DefaultCastingSeconds = 3f;
    private const float DefaultInteractionRange = 350f;

    public static WorldObjectDef From(CsvRow row)
    {
        var usesMin = Math.Max(1, row.Int("CollectCountMin"));
        var usesMax = Math.Max(1, Math.Max(row.Int("CollectCountMin"), row.Int("CollectCountMax")));
        var castingSeconds = row.Float("CastingTime") is > 0 and var casting ? casting : DefaultCastingSeconds;
        var interactionRange = row.Float("InteractionRange") is > 0 and var range ? range : DefaultInteractionRange;

        return new WorldObjectDef(
            row.Int("ObjectId"),
            row.Int("ObjectGatherType"),
            row.Int("ObjectType"),
            row.Int("CollectMethod"),
            usesMin,
            usesMax,
            castingSeconds,
            interactionRange,
            row.Int("DropItemId"),
            row.Int("FixedDropItemId"),
            row.Int("ObjectGrade"),
            row);
    }
}
