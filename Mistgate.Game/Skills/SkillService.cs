using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Skills;
using Mistgate.Game.Costs;
using Mistgate.GameData;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Skills;

/// <summary>
/// Active skills (SKILL), their level-up costs (SKILL_COST by cost group + level), the skill decks and the passives
/// that learned skills grant automatically (SKILL_PASSIVE).
/// </summary>
public sealed class SkillService(GameDbContext db, GameTables data, CharacterCostService costs)
{
    public const int MaxDecks = 5;
    public const int MaxDeckSlots = 16;

    private const int DefaultDeckId = 1;

    public CsvRow? Def(int skillId) => data.Table("SKILL").Find("SkillId", skillId);

    public Task<List<CharacterSkill>> LearnedAsync(long characterId)
    {
        return db.Skills.Where(skill => skill.CharacterId == characterId).ToListAsync();
    }

    public Task<CharacterSkill?> FindAsync(long characterId, int skillId)
    {
        return db.Skills.FirstOrDefaultAsync(skill => skill.CharacterId == characterId && skill.SkillIndex == skillId);
    }

    public async Task<SkillOutcome> LearnAsync(long characterId, int skillId)
    {
        var deleted = new List<_stack_item_info>();
        var character = await db.Characters.FirstOrDefaultAsync(x => x.Id == characterId);
        var definition = Def(skillId);

        if (character is null)
        {
            return new((int)PacketError.CommonNotExistsCharacter, deleted, []);
        }

        if (definition is null)
        {
            return new((int)PacketError.SkillNotExistSkill, deleted, []);
        }

        if (definition.Int("ClassId") is > 0 and var skillClass && skillClass != character.ClassId)
        {
            return new((int)PacketError.SkillNotClass, deleted, []);
        }

        if (character.Level < definition.Int("ReqClassLevel"))
        {
            return new((int)PacketError.SkillSmallLevel, deleted, []);
        }

        if (await FindAsync(characterId, skillId) is not null)
        {
            return new((int)PacketError.SkillAlreadyLearn, deleted, []);
        }

        var skillBook = definition.Int("SkillItemId");
        if (skillBook > 0)
        {
            var bookCost = (skillBook, Math.Max(1, definition.Int("OpenItemCost")));

            if (!await costs.TryPayAsync(characterId, [bookCost], deleted))
            {
                return new((int)PacketError.SkillSmallSkillitem, deleted, []);
            }
        }

        db.Skills.Add(new CharacterSkill { CharacterId = characterId, SkillIndex = skillId, SkillLevel = 1 });
        await db.SaveChangesAsync();

        return new(0, deleted, []);
    }

    public async Task<SkillOutcome> LevelUpAsync(long characterId, int skillId)
    {
        var deleted = new List<_stack_item_info>();
        var paid = new List<_cost_info>();
        var character = await db.Characters.FirstOrDefaultAsync(x => x.Id == characterId);
        var definition = Def(skillId);
        var skill = await FindAsync(characterId, skillId);

        if (character is null)
        {
            return new((int)PacketError.CommonNotExistsCharacter, deleted, paid);
        }

        if (definition is null)
        {
            return new((int)PacketError.SkillNotExistSkill, deleted, paid);
        }

        if (skill is null)
        {
            return new((int)PacketError.SkillNotLearn, deleted, paid);
        }

        if (skill.SkillLevel >= Math.Max(1, definition.Int("MaxSkillLevel")))
        {
            return new((int)PacketError.SkillMaxLevel, deleted, paid);
        }

        var cost = LevelUpCost(definition.Int("SkillCostGroupID"), skill.SkillLevel);
        if (cost is not null)
        {
            if (character.Level < cost.Int("PCLevel"))
            {
                return new((int)PacketError.SkillNotUpMylevel, deleted, paid);
            }

            if (!await PayLevelUpAsync(characterId, cost, deleted, paid))
            {
                return new((int)PacketError.SkillSmallCost, deleted, paid);
            }
        }

        skill.SkillLevel++;
        await db.SaveChangesAsync();

        return new(0, deleted, paid);
    }

    /// <summary>Deck slots; characters without stored decks get deck 1 from the skills slotted at creation.</summary>
    public async Task<List<CharacterSkillDeckSlot>> DeckAsync(long characterId)
    {
        var slots = await db.Set<CharacterSkillDeckSlot>()
            .Where(slot => slot.CharacterId == characterId)
            .ToListAsync();

        if (slots.Count > 0)
        {
            return slots;
        }

        var learned = await LearnedAsync(characterId);

        return learned
            .Where(skill => skill.DeckSlot is not null)
            .Select(skill => new CharacterSkillDeckSlot
            {
                CharacterId = characterId,
                DeckId = DefaultDeckId,
                SlotId = skill.DeckSlot!.Value,
                SkillId = skill.SkillIndex,
            })
            .ToList();
    }

    public static bool ValidSlot(int deckId, int slotId)
    {
        return deckId is >= 1 and <= MaxDecks && slotId is >= 0 and < MaxDeckSlots;
    }

    public async Task<int> SetSlotAsync(long characterId, int deckId, int slotId, int skillId)
    {
        if (!ValidSlot(deckId, slotId))
        {
            return (int)PacketError.SkillDeckWrongSlotIndex;
        }

        if (await FindAsync(characterId, skillId) is null)
        {
            return (int)PacketError.SkillNotLearn;
        }

        await MaterializeAsync(characterId);
        await db.SaveChangesAsync();

        var deckSlots = db.Set<CharacterSkillDeckSlot>();

        // A skill sits in one slot per deck.
        var otherSlotsOfSkill = await deckSlots
            .Where(slot => slot.CharacterId == characterId
                && slot.DeckId == deckId
                && slot.SkillId == skillId
                && slot.SlotId != slotId)
            .ToListAsync();
        deckSlots.RemoveRange(otherSlotsOfSkill);

        var target = await FindSlotAsync(characterId, deckId, slotId);
        if (target is null)
        {
            deckSlots.Add(new CharacterSkillDeckSlot
            {
                CharacterId = characterId,
                DeckId = deckId,
                SlotId = slotId,
                SkillId = skillId,
            });
        }
        else
        {
            target.SkillId = skillId;
        }

        await db.SaveChangesAsync();

        return 0;
    }

    public async Task<int> ClearSlotAsync(long characterId, int deckId, int slotId)
    {
        if (!ValidSlot(deckId, slotId))
        {
            return (int)PacketError.SkillDeckWrongSlotIndex;
        }

        await MaterializeAsync(characterId);
        await db.SaveChangesAsync();

        var slot = await FindSlotAsync(characterId, deckId, slotId);
        if (slot is null)
        {
            return (int)PacketError.SkillDeckNotExist;
        }

        db.Set<CharacterSkillDeckSlot>().Remove(slot);
        await db.SaveChangesAsync();

        return 0;
    }

    /// <summary>Passives granted by learned skills, each at level 1.</summary>
    public async Task<List<_passive_skill_info>> PassivesAsync(long characterId)
    {
        var passives = new Dictionary<int, _passive_skill_info>();

        foreach (var skill in await LearnedAsync(characterId))
        {
            if (Def(skill.SkillIndex) is not { } definition)
            {
                continue;
            }

            var passiveIds = ParseList(definition["AutoLearnPassive"]).Where(id => id > 0);
            foreach (var passiveId in passiveIds)
            {
                var row = data.Table("SKILL_PASSIVE").Find("PassiveId", passiveId);
                if (row is null || passives.ContainsKey(passiveId))
                {
                    continue;
                }

                passives[passiveId] = new _passive_skill_info
                {
                    GroupId = (uint)row.Int("PassiveGroupID"),
                    PassiveIndex = (uint)passiveId,
                    Level = 1,
                };
            }
        }

        return passives.Values.ToList();
    }

    public static int[] ParseList(string text)
    {
        return text.Trim('(', ')', ' ')
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(entry => int.TryParse(entry, out var value) ? value : 0)
            .ToArray();
    }

    /// <summary>The cost row of the next level, else the one of the current level.</summary>
    private CsvRow? LevelUpCost(int costGroup, int currentLevel)
    {
        var groupCosts = data.Table("SKILL_COST").Where("SkillGroupID", costGroup).ToList();

        return groupCosts.FirstOrDefault(row => row.Int("SkillLevel") == currentLevel + 1)
            ?? groupCosts.FirstOrDefault(row => row.Int("SkillLevel") == currentLevel);
    }

    private Task<bool> PayLevelUpAsync(long characterId, CsvRow cost, List<_stack_item_info> deleted, List<_cost_info> paid)
    {
        (int, int)[] materials =
        [
            (cost.Int("LevelUpUseItemId"), cost.Int("LevelUpItemValue")),
            (cost.Int("LevelUpUseItemId1"), cost.Int("LevelUpItemValue1")),
        ];

        (int, long)[] money =
        [
            (cost.Int("LevelUpCostType"), cost.Long("LevelUpCostValue")),
            (cost.Int("LevelUpCostType1"), cost.Long("LevelUpCostValue1")),
        ];

        return costs.TryPayAsync(characterId, materials, money, deleted, paid);
    }

    /// <summary>Make the derived default deck concrete before editing.</summary>
    private async Task MaterializeAsync(long characterId)
    {
        var hasStoredDeck = await db.Set<CharacterSkillDeckSlot>().AnyAsync(slot => slot.CharacterId == characterId);
        if (hasStoredDeck)
        {
            return;
        }

        db.Set<CharacterSkillDeckSlot>().AddRange(await DeckAsync(characterId));
    }

    private Task<CharacterSkillDeckSlot?> FindSlotAsync(long characterId, int deckId, int slotId)
    {
        return db.Set<CharacterSkillDeckSlot>().FirstOrDefaultAsync(slot =>
            slot.CharacterId == characterId && slot.DeckId == deckId && slot.SlotId == slotId);
    }
}
