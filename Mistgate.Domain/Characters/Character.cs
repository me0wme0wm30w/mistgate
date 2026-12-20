using Mistgate.Domain.Accounts;
using Mistgate.Domain.Items;
using Mistgate.Domain.Quests;
using Mistgate.Domain.Skills;

namespace Mistgate.Domain.Characters;

/// <summary>A playable character and everything the login data burst sends about it.</summary>
public sealed class Character
{
    public long Id { get; set; }
    public long AccountId { get; set; }
    public Account Account { get; set; } = null!;

    public int WorldId { get; set; }
    public int Slot { get; set; }
    public string Name { get; set; } = "";
    public int ClassId { get; set; }

    public int Level { get; set; } = 1;
    public long Exp { get; set; }
    public int CombatPoint { get; set; }
    public int PlaytimeSeconds { get; set; }

    // Appearance (CLIENT_LOBBY_CREATE_CHARACTER)
    public int HairColorIndex { get; set; }
    public int ClothesColorIndex { get; set; }
    public int CostumeId { get; set; }
    public List<CustomizeEntry> Customization { get; set; } = [];

    public WorldLocation Location { get; set; } = new();
    public Vitals Vitals { get; set; } = new();

    /// <summary>Operator chat mute: the character's chat lines and whispers are dropped until this time (UTC).</summary>
    public DateTime? MutedUntil { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastLoginAt { get; set; }

    /// <summary>When the character last left the world (logout, disconnect); null = never.</summary>
    public DateTime? LastLogoutAt { get; set; }

    /// <summary>Soft delete (CLIENT_LOBBY_CHARACTER_DELETE); the lobby shows del_time.</summary>
    public DateTime? DeletedAt { get; set; }

    public List<InventoryItem> Items { get; set; } = [];
    public List<CharacterCurrency> Currencies { get; set; } = [];
    public List<CharacterSkill> Skills { get; set; } = [];
    public List<QuickSlot> QuickSlots { get; set; } = [];
    public List<CharacterQuest> Quests { get; set; } = [];
    public List<GameOption> Options { get; set; } = [];
}
