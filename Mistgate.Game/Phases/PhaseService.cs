using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Characters;
using Mistgate.Game.Characters;
using Mistgate.Game.Costs;
using Mistgate.Game.Rewards;
using Mistgate.Game.Skills;
using Mistgate.GameData;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Phases;

/// <summary>
/// Class phases (CLASS_PHASE): a character can unlock other classes (the phase class list of its origin class, paid with
/// the matching phase cost or the phase item) and switch between unlocked ones. Each class keeps the look chosen for it
/// (the origin's at character creation, a phase's when it is unlocked): switching stores the active class's look and
/// puts on the target class's.
/// </summary>
public sealed class PhaseService(GameDbContext db, GameTables data, ProfileService profiles, CharacterCostService costs)
{
    private DbSet<ClassCustomizeEntry> Looks => db.Set<ClassCustomizeEntry>();

    public CsvRow? Def(int originClass) => data.Table("CLASS_PHASE").Find("Class", originClass);

    public async Task<int> OriginAsync(long characterId, int currentClass)
    {
        var profile = await profiles.FindAsync(characterId);

        return profile?.OriginClass is > 0 and var originClass ? originClass : currentClass;
    }

    public Task<List<CharacterPhase>> OpenAsync(long characterId)
    {
        return db.Set<CharacterPhase>()
            .Where(phase => phase.CharacterId == characterId)
            .ToListAsync();
    }

    public async Task<PhaseCreateResult> CreateAsync(
        long characterId,
        int phaseClass,
        bool useItem,
        IEnumerable<customize_info> customization)
    {
        var character = await db.Characters.FirstOrDefaultAsync(x => x.Id == characterId);

        if (character is null)
        {
            return new((int)PacketError.CommonNotExistsCharacter, []);
        }

        var origin = await OriginAsync(characterId, character.ClassId);
        if (Def(origin) is not { } definition)
        {
            return new((int)PacketError.CharacterPhaseCreateFailOriginClass, []);
        }

        var phaseClasses = SkillService.ParseList(definition["PhaseClass"]);
        var phaseIndex = Array.IndexOf(phaseClasses, phaseClass);

        if (phaseIndex < 0)
        {
            return new((int)PacketError.CharacterPhaseCreateFailWrongClass, []);
        }

        if (phaseClass == origin || await IsUnlockedAsync(characterId, phaseClass))
        {
            return new((int)PacketError.CharacterPhaseCreateFailAlreadyOpen, []);
        }

        var paid = new List<_cost_info>();
        var payError = await PayAsync(characterId, definition, phaseIndex, useItem, paid);

        if (payError != 0)
        {
            return new(payError, []);
        }

        var profile = await profiles.GetAsync(characterId);
        if (profile.OriginClass == 0)
        {
            profile.OriginClass = character.ClassId;
        }

        db.Set<CharacterPhase>().Add(new CharacterPhase { CharacterId = characterId, PhaseClass = phaseClass });
        StoreLook(characterId, phaseClass, customization.Select(part => new CustomizeEntry { Type = part.Type, Value = part.Value }));
        await db.SaveChangesAsync();

        return new(0, paid);
    }

    public async Task<int> SwitchAsync(long characterId, int phaseClass)
    {
        var character = await db.Characters
            .Include(x => x.Customization)
            .FirstOrDefaultAsync(x => x.Id == characterId);
        if (character is null)
        {
            return (int)PacketError.CommonNotExistsCharacter;
        }

        if (character.ClassId == phaseClass)
        {
            return (int)PacketError.CharacterPhaseFailSameClass;
        }

        var profile = await profiles.GetAsync(characterId);
        var origin = profile.OriginClass > 0 ? profile.OriginClass : character.ClassId;
        var isOpen = phaseClass == origin || await IsUnlockedAsync(characterId, phaseClass);

        if (!isOpen)
        {
            return (int)PacketError.CharacterPhaseFailNotOpen;
        }

        if (profile.OriginClass == 0)
        {
            profile.OriginClass = character.ClassId;
        }

        await SwapLookAsync(character, phaseClass);
        character.ClassId = phaseClass;
        profile.PhaseUpdatedAt = UnixTime.Now;
        await db.SaveChangesAsync();

        return 0;
    }

    /// <summary>Keeps the active class's look aside and puts on <paramref name="targetClass"/>'s (none stored = default look).</summary>
    private async Task SwapLookAsync(Character character, int targetClass)
    {
        var stored = await Looks
            .Where(entry => entry.CharacterId == character.Id && entry.ClassId == targetClass)
            .OrderBy(entry => entry.Id)
            .ToListAsync();
        Looks.RemoveRange(stored);

        StoreLook(character.Id, character.ClassId, character.Customization);

        character.Customization.Clear();
        character.Customization.AddRange(stored.Select(entry => new CustomizeEntry { Type = entry.Type, Value = entry.Value }));
    }

    private void StoreLook(long characterId, int classId, IEnumerable<CustomizeEntry> look)
    {
        Looks.AddRange(look.Select(part => new ClassCustomizeEntry
        {
            CharacterId = characterId,
            ClassId = classId,
            Type = part.Type,
            Value = part.Value,
        }));
    }

    private Task<bool> IsUnlockedAsync(long characterId, int phaseClass)
    {
        return db.Set<CharacterPhase>()
            .AnyAsync(phase => phase.CharacterId == characterId && phase.PhaseClass == phaseClass);
    }

    /// <summary>Pays the unlock with the phase item or with the cost at the phase's index; returns 0 or the error.</summary>
    private async Task<int> PayAsync(
        long characterId,
        CsvRow definition,
        int phaseIndex,
        bool useItem,
        List<_cost_info> paid)
    {
        if (useItem)
        {
            var phaseItem = (definition.Int("PhaseCreateItemUseId"), Math.Max(1, definition.Int("ItemCount")));
            var itemPaid = await costs.TryPayAsync(characterId, [phaseItem]);

            return itemPaid ? 0 : (int)PacketError.CharacterPhaseCreateFailNotEnoughItemCount;
        }

        var costTypes = SkillService.ParseList(definition["PhaseCreateCost"]);
        var costValues = RewardService.Longs(definition, "PhaseCreateCost_Value");
        var cost = (costTypes.ElementAtOrDefault(phaseIndex), costValues.ElementAtOrDefault(phaseIndex));
        var moneyPaid = await costs.TryPayAsync(characterId, [], [cost], null, paid);

        return moneyPaid ? 0 : (int)PacketError.CharacterPhaseCreateFailNotEnoughMoney;
    }
}
