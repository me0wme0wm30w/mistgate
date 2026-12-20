namespace Mistgate.Domain.Characters;

/// <summary>
/// Per-character scalar state that is not part of the core character row: profile text, titles, player kill mode /
/// alignment points, active skill deck, class phase bookkeeping, energy, ad counters. One row per character.
/// </summary>
public sealed class CharacterProfile
{
    public long CharacterId { get; set; }

    public string Profile { get; set; } = "";
    public string CustomTitle { get; set; } = "";
    public bool CustomTitleShow { get; set; }
    public int EndlessTitleId { get; set; }
    public int EndlessTitleBg { get; set; }

    /// <summary>Player kill (PvP) mode: PK_MODE.PkMode (1 = peace). Column "PkMode".</summary>
    public int PlayerKillMode { get; set; } = 1;

    /// <summary>
    /// Alignment points (client "Alignment Points", wire pk_point; grade from PK_GRADE). Column "PkPoint".
    /// </summary>
    public int AlignmentPoints { get; set; }

    public int DailyKillCount { get; set; }
    public int DailyDeathCount { get; set; }

    /// <summary>Active skill deck (_character_skill_deck.deckId).</summary>
    public int CurrentDeckId { get; set; } = 1;

    /// <summary>Class the character was created with (CLASS_PHASE origin); 0 = Character.ClassId.</summary>
    public int OriginClass { get; set; }

    /// <summary>Unix seconds of the last phase (class) switch.</summary>
    public long PhaseUpdatedAt { get; set; }

    public int EnergyPoint { get; set; }

    public int AdsViewCount { get; set; }
    public int AdsViewPoint { get; set; }

    /// <summary>UTC day the ad counter belongs to (yyyyMMdd).</summary>
    public int AdsDay { get; set; }

    public int CaptchaReauthLevel { get; set; }
    public long CaptchaNextAuthAt { get; set; }

    /// <summary>Unix seconds of the last server change / one-user rebirth.</summary>
    public long LastServerChangeAt { get; set; }

    public long LastRebirthAt { get; set; }

    /// <summary>
    /// Escape position: field spot saved on entering a dungeon/instance and updated on arriving in a field map;
    /// leaving an instance and the escape-position warp return there. 0 = none.
    /// </summary>
    public int EscapeStageId { get; set; }

    public float EscapeX { get; set; }
    public float EscapeY { get; set; }
    public float EscapeZ { get; set; }

    /// <summary>
    /// Unix seconds of the last escape / emergency warp (cooldown SYSTEM_DATA.CommonSafetyResetTime).
    /// </summary>
    public long EscapeWarpAt { get; set; }

    /// <summary>
    /// Unix seconds of the daily / weekly reset boundary last applied to this character (Game.Time.ResetClockRegistry).
    /// </summary>
    public long LastDailyResetAt { get; set; }

    public long LastWeeklyResetAt { get; set; }
}
