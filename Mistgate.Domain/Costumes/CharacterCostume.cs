namespace Mistgate.Domain.Costumes;

/// <summary>A costume the character owns (_costume_info), with its chosen palette.</summary>
public sealed class CharacterCostume
{
    public long CharacterId { get; set; }

    /// <summary>COSTUME.CostumeId.</summary>
    public int CostumeId { get; set; }

    public int PaletteGroupId { get; set; }
    public int PaletteMainId { get; set; }
    public int PaletteMainBrightness { get; set; }
    public int PaletteSubId { get; set; }
    public int PaletteSubBrightness { get; set; }

    /// <summary>
    /// Upgrade step reached through CLIENT_GAME_COSTUME_UPGRADE (COSTUME_ITEM rows); 0 = never upgraded.
    /// </summary>
    public int UpgradeLevel { get; set; }

    public DateTime AcquiredAt { get; set; } = DateTime.UtcNow;
}
