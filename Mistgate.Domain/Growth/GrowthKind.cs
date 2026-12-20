namespace Mistgate.Domain.Growth;

/// <summary>What a <see cref="CharacterGrowth"/> row tracks. Key meaning depends on the kind.</summary>
public enum GrowthKind
{
    /// <summary>Key = 0; Grade = mastery level-limit step.</summary>
    MasteryLimit = 2,

    /// <summary>Key = POTENTIAL.Potential_Id; Level.</summary>
    Potential = 3,

    /// <summary>Key = HOLYSTUFF.HolyStuffID; Grade (0 = locked), Level = slot level.</summary>
    HolyStuff = 4,

    /// <summary>Key = DRAGONGEAR_BLESS_DEFINE.RowId (slot id); Level, Exp, Grade = slot number.</summary>
    DragonBless = 5,

    /// <summary>
    /// Key = VEHICLE.VehicleGroupId; Grade = VEHICLE.Grade reached (0 = locked), Level = level, Exp = exp toward the
    /// next level.
    /// </summary>
    Vehicle = 6,

    /// <summary>Key = PET.PetId; Grade = pet grade.</summary>
    Pet = 7,

    /// <summary>Key = NPC_PRAY id; Level = promise point, Exp = fail point.</summary>
    Pray = 8,

    /// <summary>Key = compose fail point type; Exp = accumulated fail points.</summary>
    ComposeFail = 9,

    /// <summary>Key = ITEM_MAKE id; Level = made count, Exp = tried count.</summary>
    MakeCount = 10,

    /// <summary>Key = 0; Grade = opened awaken grade.</summary>
    Awaken = 11,

    /// <summary>Key = inventory type (1 = backpack, 2 = warehouse, 3 = xdraco storage); Level = extend count.</summary>
    InvenExtend = 12,

    /// <summary>Key = treasure id; Grade = 1 found, 2 opened.</summary>
    Treasure = 13,

    /// <summary>Key = deck kind (BindingKind); Level = active deck index.</summary>
    ActiveDeck = 14,

    /// <summary>Key = pet deck slot id; Level = 1 when extended.</summary>
    PetSlot = 15,

    /// <summary>Key = mystical piece slot index; Level = 1 when opened.</summary>
    MysticalPieceSlot = 16,

    /// <summary>Key = 0; Level = 1 when sickness-recovery support is registered, Exp = sickness stacks.</summary>
    Sickness = 17,

    /// <summary>Key = 0; Level = support count, Exp = last support unix time.</summary>
    UnsealingSupport = 18,

    /// <summary>Key = 0; Level = 1 when the costume sub weapon is hidden.</summary>
    CostumeSubWeapon = 19,

    /// <summary>
    /// Key 0: Level = equipped ride vehicle index (VEHICLE_RIDE), Grade = 1 while riding. Key 1: Level = equipped
    /// vehicle group.
    /// </summary>
    VehicleRide = 20,

    /// <summary>Key = 0; Level = pending multi-smelting successes, Exp = pending broken count.</summary>
    SmeltingMulti = 21,

    /// <summary>Key = VEHICLE_RIDE.VehicleId; Level = 1 when bought.</summary>
    VehicleOwned = 22,

    /// <summary>
    /// Key = 0; Exp = exp booster ("Vigor") seconds left, Level = seconds charged by gathering today, Grade = day
    /// (yyyymmdd) of that count.
    /// </summary>
    ExpBooster = 23,
}
