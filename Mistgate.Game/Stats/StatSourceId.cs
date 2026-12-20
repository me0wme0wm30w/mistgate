namespace Mistgate.Game.Stats;

/// <summary>
/// Stat-source ids = _stat_contents_info.stat_contents_id: the ids listed in STATUS_INFO.InfoValueAdd (1..45). The
/// client's stat detail popup sums the values of a row's InfoValueAdd ids (row builder), so the extra ids
/// (3, 16, 17, 18, 24, 29, 35, 41, 13) fold into their parent row. Labels are the STATUS_INFO rows' STRING_TEMPLATE
/// texts. Only the sources this server computes are named.
/// </summary>
public static class StatSourceId
{
    /// <summary>LEVEL row + CLASS constants.</summary>
    public const int Level = 1;

    /// <summary>Worn gear: ITEM_ATTRIBUTE base, random/stamp options, fixed passives, ITEM_SET bonuses.</summary>
    public const int Equipment = 2;

    /// <summary>Gear enhancement (ITEM_SMELTING_ATTRIBUTE); folds into Equipment.</summary>
    public const int Enhance = 3;

    /// <summary>"Special enchant your equipment": gear refine (ITEM_EQUIP_REFINE_ATTRIBUTE). Inferred mapping.</summary>
    public const int Enchant = 4;
    public const int MagicStone = 5;

    /// <summary>Spirits (pets): PET global attributes, deck pet skills.</summary>
    public const int Spirit = 6;

    /// <summary>"Award your Spirit a treasure": spirit treasures worn by deck spirits.</summary>
    public const int Treasure = 7;

    /// <summary>Constitution = CHARACTER_MASTERY (+ level-limit step).</summary>
    public const int Constitution = 8;

    /// <summary>Inner Force = CHARACTER_FORCE panels ("Inner Force loci training") + CHARACTER_FORCE_BLOOD.</summary>
    public const int InnerForce = 9;

    /// <summary>Codex = ITEM_COLLECTION.</summary>
    public const int Codex = 11;

    /// <summary>Active buffs ("Other").</summary>
    public const int Buff = 12;

    /// <summary>Clan Tech = GUILD_DEV_LEVEL member attributes.</summary>
    public const int ClanTech = 14;
    public const int Skill = 15;

    /// <summary>Magic stone trance; folds into MagicStone.</summary>
    public const int MagicStoneTrance = 16;

    /// <summary>Spirit treasure special enhancement (ITEM_SP_TREASURE_TRANCE); folds into Treasure.</summary>
    public const int TreasureTrance = 17;

    /// <summary>Solitude Training = CLOSED_TRAINING_LEVEL / _COLLECT.</summary>
    public const int SolitudeTraining = 19;
    public const int MysticalPiece = 23;

    /// <summary>Mystical piece trance ("Special Enhancement"); folds into MysticalPiece.</summary>
    public const int MysticalPieceTrance = 24;

    /// <summary>Wearable: owned COSTUME possession effects and worn luxury costumes.</summary>
    public const int Wearable = 25;

    /// <summary>Mystique ("Upgrade the Mystiques") = HOLYSTUFF grade/level. Inferred mapping.</summary>
    public const int Mystique = 26;
    public const int Potential = 31;
    public const int MagicalSoulOrb = 33;

    /// <summary>Cosmic Harmony = HEAVEN_TRAINING nodes and grade. Inferred mapping.</summary>
    public const int CosmicHarmony = 37;
    public const int DivineDragonDescent = 38;

    /// <summary>Dragon Artifact Benediction = DRAGONGEAR_BLESS_OPTION.</summary>
    public const int DragonArtifactBenediction = 39;
    public const int ScriptureHall = 42;

    /// <summary>
    /// "Primal Force on the equipment's Void Resonance slots": gear hole options and socketed jewels. Inferred mapping.
    /// </summary>
    public const int PrimalForce = 43;

    /// <summary>Divine Chart ("restoring the Divine Chart") = HOLY_PUZZLE pieces and passives. Inferred mapping.</summary>
    public const int DivineChart = 45;
}
