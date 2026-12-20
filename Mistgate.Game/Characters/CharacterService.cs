using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Characters;
using Mistgate.Domain.Items;
using Mistgate.Domain.Quests;
using Mistgate.Domain.Skills;
using Mistgate.Game.Items;
using Mistgate.GameData;
using Mistgate.Persistence;

namespace Mistgate.Game.Characters;

/// <summary>Character lifecycle: creation from the class template, lookup, soft delete, location persistence.</summary>
public sealed class CharacterService(GameDbContext db, GameTables data)
{
    public const int MaxNameLength = 12;

    /// <summary>quest_type of the main quest line (QUEST_001 table).</summary>
    public const int MainQuestType = 1;

    public Task<List<Character>> ListAsync(long accountId, int worldId) =>
        db.Characters
            .Include(character => character.Customization)
            .Where(character => character.AccountId == accountId && character.WorldId == worldId && character.DeletedAt == null)
            .OrderBy(character => character.Slot)
            .ToListAsync();

    /// <summary>The account's most recently logged-in, not deleted character (reconnect resume).</summary>
    public Task<Character?> LastPlayedAsync(long accountId) =>
        db.Characters
            .Where(character => character.AccountId == accountId && character.DeletedAt == null)
            .OrderByDescending(character => character.LastLoginAt)
            .FirstOrDefaultAsync();

    public Task<Character?> FindAsync(long id) =>
        db.Characters
            .Include(character => character.Customization)
            .FirstOrDefaultAsync(character => character.Id == id && character.DeletedAt == null);

    /// <summary>Character with everything the login data burst needs.</summary>
    public Task<Character?> LoadFullAsync(long id) =>
        db.Characters
            .Include(character => character.Customization)
            .Include(character => character.Items).ThenInclude(item => item.RandomOptions)
            .Include(character => character.Skills)
            .Include(character => character.Quests)
            .Include(character => character.Currencies)
            .Include(character => character.QuickSlots)
            .Include(character => character.Options)
            .AsSplitQuery()
            .FirstOrDefaultAsync(character => character.Id == id && character.DeletedAt == null);

    public async Task<(Character? Character, CreateCharacterError Error)> CreateAsync(
        long accountId,
        int worldId,
        string name,
        int classId,
        int hairColor,
        int clothesColor,
        int costumeId,
        IEnumerable<CustomizeEntry> customization)
    {
        name = name.Trim();
        if (name.Length is 0 or > MaxNameLength)
        {
            return (null, CreateCharacterError.InvalidName);
        }

        if (await db.Characters.AnyAsync(character => character.Name == name))
        {
            return (null, CreateCharacterError.NameTaken);
        }

        var template = data.StartFor(classId);
        var slot = await NextSlotAsync(accountId, worldId);

        var created = new Character
        {
            AccountId = accountId,
            WorldId = worldId,
            Slot = slot,
            Name = name,
            ClassId = classId,
            HairColorIndex = hairColor,
            ClothesColorIndex = clothesColor,
            CostumeId = costumeId != 0 ? costumeId : template.InitCostume,
            Customization = customization.ToList(),
            Location = StartLocation(template),
            Items = StartingItems(template),
            // Starting potions sit in the auto-use quick slots.
            QuickSlots = template.QuickSlotItems
                .Select(quickItem => new QuickSlot { SlotIndex = quickItem.SlotIndex, ItemIndex = quickItem.ItemId })
                .ToList(),
            // Starting skills are learned at level 1, in deck order.
            Skills = template.StartingSkills
                .Select((skill, deckSlot) => new CharacterSkill { SkillIndex = skill, SkillLevel = 1, DeckSlot = deckSlot })
                .ToList(),
            Quests = StartingQuests(template),
        };

        db.Characters.Add(created);
        await db.SaveChangesAsync();

        return (created, CreateCharacterError.None);
    }

    private async Task<int> NextSlotAsync(long accountId, int worldId)
    {
        var highestSlot = await db.Characters
            .Where(character => character.AccountId == accountId && character.WorldId == worldId)
            .Select(character => (int?)character.Slot)
            .MaxAsync();

        return highestSlot is { } highest ? highest + 1 : 0;
    }

    private static WorldLocation StartLocation(ClassCreate template) => new()
    {
        StageId = template.InitStageId,
        X = template.InitPosition.ElementAtOrDefault(0),
        Y = template.InitPosition.ElementAtOrDefault(1),
        Z = template.InitPosition.ElementAtOrDefault(2),
    };

    /// <summary>Starting gear comes equipped; the quick-slot potions go into the bag.</summary>
    private List<InventoryItem> StartingItems(ClassCreate template)
    {
        var gear = template.StartingItems.Select(itemId => new InventoryItem
        {
            ItemIndex = itemId,
            IsEquipped = true,
            EquipSlot = StartingEquipSlot(itemId),
        });

        var potions = template.QuickSlotItems.Select(quickItem => new InventoryItem
        {
            ItemIndex = quickItem.ItemId,
            StackCount = quickItem.Count,
        });

        return gear.Concat(potions).ToList();
    }

    private int? StartingEquipSlot(int itemId)
    {
        if (data.Table("ITEM").Find("ItemId", itemId) is not { } itemRow)
        {
            return null;
        }

        var equipSlot = EquipService.SlotFor(data, itemRow);

        return equipSlot > 0 ? equipSlot : null;
    }

    /// <summary>The main quest line starts at the class's QuestStartId.</summary>
    private static List<CharacterQuest> StartingQuests(ClassCreate template)
    {
        if (template.QuestStartId <= 0)
        {
            return [];
        }

        return
        [
            new CharacterQuest
            {
                QuestIndex = template.QuestStartId,
                State = QuestState.InProgress,
                QuestType = MainQuestType,
            },
        ];
    }

    public async Task<bool> DeleteAsync(long accountId, long characterId)
    {
        var character = await db.Characters.FirstOrDefaultAsync(row => row.Id == characterId && row.AccountId == accountId);
        if (character is null)
        {
            return false;
        }

        character.DeletedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();

        return true;
    }

    public async Task SaveLocationAsync(long characterId, float x, float y, float z, int? stageId = null)
    {
        var character = await db.Characters.FirstOrDefaultAsync(row => row.Id == characterId);
        if (character is null)
        {
            return;
        }

        character.Location.X = x;
        character.Location.Y = y;
        character.Location.Z = z;

        if (stageId is { } stage)
        {
            character.Location.StageId = stage;
        }

        await db.SaveChangesAsync();
    }

    public async Task SetOptionAsync(long characterId, int optionType, int value)
    {
        var option = await db.Options.FirstOrDefaultAsync(row => row.CharacterId == characterId && row.OptionType == optionType);

        if (option is null)
        {
            db.Options.Add(new GameOption { CharacterId = characterId, OptionType = optionType, Value = value });
        }
        else
        {
            option.Value = value;
        }

        await db.SaveChangesAsync();
    }

    public async Task TouchLoginAsync(Character character)
    {
        character.LastLoginAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
    }
}
