using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Costumes;
using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;
using Mistgate.Game.Items;
using Mistgate.GameData;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Costumes;

/// <summary>
/// Owned costumes (<see cref="CharacterCostume"/>), worn costume per part and hidden parts
/// (<see cref="CharacterSlotBinding"/> kinds Costume / CostumeHide / LuxuryCostume / LuxuryHide). Prices come from
/// COSTUME (PurchaseMoney*, DyeingCost*).
/// </summary>
public sealed class CostumeService(GameDbContext db, ItemOpsService itemOps, GrowthService growth)
{
    /// <summary>COSTUME price type that is paid in items rather than currency.</summary>
    private const int ItemPriceType = 2;

    private const int MaxCostumePart = 6;
    private const int MaxUpgradeStep = 3;
    private const int UpgradeMaterialSlots = 6;

    private DbSet<CharacterCostume> Set => db.Set<CharacterCostume>();

    public CsvRow? Def(int costumeId) => itemOps.Table("COSTUME").Find("CostumeId", costumeId);

    public Task<CharacterCostume?> FindAsync(long characterId, int costumeId)
    {
        return Set.FirstOrDefaultAsync(costume => costume.CharacterId == characterId && costume.CostumeId == costumeId);
    }

    public Task<List<CharacterCostume>> ListAsync(long characterId)
    {
        return Set.Where(costume => costume.CharacterId == characterId).ToListAsync();
    }

    /// <summary>Owned, the character's creation costume, or a free basic costume.</summary>
    public async Task<bool> CanWearAsync(long characterId, int costumeId)
    {
        var definition = Def(costumeId);
        if (definition is null)
        {
            return false;
        }

        if (await FindAsync(characterId, costumeId) is not null)
        {
            return true;
        }

        var character = await itemOps.CharacterAsync(characterId);

        return character?.CostumeId == costumeId
            || definition.Int("BasicType") > 0
            || definition.Long("PurchaseMoneyValue") == 0;
    }

    /// <summary>Cost of a COSTUME price triple: type 1 = currency (id, value), type 2 = item (id, count).</summary>
    public static (List<(int, long)> Items, List<(int, long)> Costs) Price(CsvRow definition, string prefix)
    {
        var type = definition.Int(prefix + "Type");
        var id = definition.Int(prefix + "Id");
        var value = definition.Long(prefix + "Value");

        if (id <= 0 || value <= 0)
        {
            return ([], []);
        }

        return type == ItemPriceType ? ([(id, value)], []) : ([], [(id, value)]);
    }

    public static _costume_info View(CharacterCostume costume)
    {
        return new _costume_info
        {
            CostumeId = costume.CostumeId,
            PaletteGroupId = costume.PaletteGroupId,
            PaletteMainId = costume.PaletteMainId,
            PaletteMainBrightness = costume.PaletteMainBrightness,
            PaletteSubId = costume.PaletteSubId,
            PaletteSubBrightness = costume.PaletteSubBrightness,
        };
    }

    public static void Apply(CharacterCostume costume, _costume_info? info)
    {
        if (info is null)
        {
            return;
        }

        costume.PaletteGroupId = info.PaletteGroupId;
        costume.PaletteMainId = info.PaletteMainId;
        costume.PaletteMainBrightness = info.PaletteMainBrightness;
        costume.PaletteSubId = info.PaletteSubId;
        costume.PaletteSubBrightness = info.PaletteSubBrightness;
    }

    public async Task<int> PurchaseAsync(long characterId, _costume_info info, ItemChanges changes)
    {
        var definition = Def(info.CostumeId);
        if (definition is null)
        {
            return ItemOpsService.ErrNotFound;
        }

        if (await FindAsync(characterId, info.CostumeId) is not null)
        {
            return ItemOpsService.ErrState;
        }

        var character = await itemOps.CharacterAsync(characterId);
        if (character is not null && !CanBuy(definition, character.ClassId, character.Level))
        {
            return ItemOpsService.ErrState;
        }

        var (items, costs) = Price(definition, "PurchaseMoney");

        var result = await itemOps.ChargeAsync(characterId, changes, items, costs);
        if (result != ItemOpsService.Ok)
        {
            return result;
        }

        var owned = new CharacterCostume { CharacterId = characterId, CostumeId = info.CostumeId };
        Apply(owned, info);
        Set.Add(owned);

        return ItemOpsService.Ok;
    }

    public async Task<int> DyeAsync(long characterId, _costume_info info, ItemChanges changes)
    {
        var definition = Def(info.CostumeId);
        var owned = await FindAsync(characterId, info.CostumeId);

        if (definition is null || owned is null)
        {
            return ItemOpsService.ErrNotFound;
        }

        var (items, costs) = Price(definition, "DyeingCost");

        var result = await itemOps.ChargeAsync(characterId, changes, items, costs);
        if (result != ItemOpsService.Ok)
        {
            return result;
        }

        Apply(owned, info);

        return ItemOpsService.Ok;
    }

    /// <summary>Wear a costume on its part; returns (error, part, costume previously worn there).</summary>
    public async Task<(int Result, int Parts, int Previous)> EquipAsync(long characterId, int costumeId)
    {
        var definition = Def(costumeId);
        if (definition is null || !await CanWearAsync(characterId, costumeId))
        {
            return (ItemOpsService.ErrNotFound, 0, 0);
        }

        var part = definition.Int("CostumePartsType");
        var previous = await growth.BindAsync(characterId, BindingKind.Costume, 0, part, costumeId);

        return (ItemOpsService.Ok, part, (int)(previous == costumeId ? 0 : previous));
    }

    public async Task<(int Result, int Parts)> UnequipAsync(long characterId, int costumeId)
    {
        var released = await growth.UnbindValueAsync(characterId, BindingKind.Costume, costumeId);

        if (released.Count == 0)
        {
            return (ItemOpsService.ErrNotFound, Def(costumeId)?.Int("CostumePartsType") ?? 0);
        }

        return (ItemOpsService.Ok, released[0].Slot);
    }

    /// <summary>
    /// COSTUME_ITEM row for an upgrade step. Key = literal CostumeItemId
    /// &lt;class:1&gt;&lt;COSTUME_PARTS:2&gt;&lt;step:2&gt;
    /// (classes 1-5, parts 1 WEAPON..6 WAIST, steps 1-3); rows are not in part order, so look up by key only.
    /// The table's materials are not real items, so in practice no costume can be upgraded.
    /// </summary>
    public CsvRow? UpgradeStep(CsvRow definition, int step)
    {
        var part = definition.Int("CostumePartsType");

        if (part < 1 || part > MaxCostumePart || step < 1 || step > MaxUpgradeStep)
        {
            return null;
        }

        var key = definition.Int("ClassId") * 10000 + part * 100 + step;

        return itemOps.Table("COSTUME_ITEM").Find("CostumeItemId", key);
    }

    /// <summary>
    /// CLIENT_GAME_COSTUME_UPGRADE: raise an owned costume one COSTUME_ITEM step, paying that step's NeedItem materials.
    /// Tracked changes; caller saves. Returns a PacketError / ItemOpsService code (0 = upgraded).
    /// </summary>
    public async Task<int> UpgradeAsync(long characterId, int costumeId, ItemChanges changes)
    {
        var definition = Def(costumeId);
        var owned = await FindAsync(characterId, costumeId);

        if (definition is null || owned is null)
        {
            return (int)PacketError.CostumeNotExistsCostume;
        }

        var step = UpgradeStep(definition, owned.UpgradeLevel + 1);
        if (step is null || HasUnknownMaterial(step))
        {
            return (int)PacketError.CostumeNotComplateCondition;
        }

        var materials = Enumerable.Range(1, UpgradeMaterialSlots)
            .Select(slot => (step.Int($"NeedItem{slot:00}Id"), step.Long($"NeedItem{slot:00}Count")))
            .ToList();

        var result = await itemOps.ChargeAsync(characterId, changes, materials);
        if (result != ItemOpsService.Ok)
        {
            return result;
        }

        owned.UpgradeLevel++;

        return ItemOpsService.Ok;
    }

    public Task SaveAsync() => db.SaveChangesAsync();

    private static bool CanBuy(CsvRow definition, int classId, int level)
    {
        var requiredClass = definition.Int("ClassId");

        if (requiredClass > 0 && requiredClass != classId)
        {
            return false;
        }

        return definition.Int("PurchaseAbleLevel") <= level;
    }

    /// <summary>A required material that is no ITEM row is refused rather than treated as paid.</summary>
    private bool HasUnknownMaterial(CsvRow step)
    {
        return Enumerable.Range(1, UpgradeMaterialSlots).Any(slot =>
            step.Int($"NeedItem{slot:00}Count") > 0
            && itemOps.Table("ITEM").Find("ItemId", step.Int($"NeedItem{slot:00}Id")) is null);
    }
}
