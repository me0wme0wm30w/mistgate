namespace Mistgate.GameData;

/// <summary>
/// New-character template per class (CLASS_CREATE): start location, starting gear, skills, first quest and the starting
/// potions bound to the auto-use quick slots.
/// </summary>
public sealed record ClassCreate(
    int ClassId,
    int InitStageId,
    float[] InitPosition,
    int[] StartingItems,
    int InitCostume,
    int[] StartingSkills,
    int QuestStartId,
    QuickSlotGrant[] QuickSlotItems);
