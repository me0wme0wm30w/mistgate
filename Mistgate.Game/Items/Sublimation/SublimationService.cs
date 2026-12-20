using Mistgate.Domain.Growth;
using Mistgate.Domain.Items;
using Mistgate.Game.Costs;
using Mistgate.Game.Growth;
using Mistgate.Game.Rolls;
using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.Items.Sublimation;

/// <summary>
/// The Altar of Sublimation: three legendary magic stones, spectrumites or spirit treasures of one recipe
/// (ITEM_LOFTY_MATERIAL) become one mythic item of its reward group (ITEM_LOFTY_REWARD).
/// <list type="bullet">
/// <item>The altar only works in the recipe's PossibleStageId stages, with three distinct materials, each matching
/// its slot's grade, tier, main type and sub types, not locked, worn or slotted (magic stone decks, spirit gear).</item>
/// <item>Every attempt pays the recipe's LoftyCost currencies / items and uses up the two side materials.</item>
/// <item>The success rate is the sum of the three materials' IndividualSuccessProbability (ITEM_LOFTY_PROBABILITY
/// by grade, tier, type and special enhancement step), out of 100000: "the higher the special enhancement stage, the
/// higher the success chance".</item>
/// <item>A success also uses up the center material and grants one reward, picked by NormalRewardProbability; every
/// material whose ITEM_LOFTY_MATCHING entry names a reward adds that reward's SpecialRewardAddProbability ("registering
/// the same item raises the chance of the same mythic item", a separate roll from the success roll).</item>
/// <item>A failure keeps the center material exactly as it was ("the center slot material is returned with all its
/// conditions").</item>
/// <item>GreateSuccessProbability marks a success as a great success; XDracoProbability is the chance that the reward
/// is the tradable variant of the reward item (otherwise the non-tradable one). Both are 0 in the current tables.</item>
/// </list>
/// The center material is the second of the three (the middle slot); that slot order is inferred.
/// </summary>
public sealed class SublimationService(
    ItemOpsService itemOps,
    SublimationRegistry registry,
    GrowthRollRegistry rolls,
    ItemUseRegistry itemUses,
    GrowthService growth,
    WorldService world)
{
    public const int MaterialCount = 3;

    /// <summary>Index of the center slot in the request's material list.</summary>
    public const int CenterSlot = 1;

    private const int TradableType = 1;

    /// <summary>Bindings that hold an item a sublimation material may be (it must not be slotted in any of them).</summary>
    private static readonly BindingKind[] SlottingKinds =
        [BindingKind.MagicStone, BindingKind.MagicStoneDeck, BindingKind.PetEquip];

    public async Task<SublimationOutcome> SublimateAsync(
        long characterId,
        int loftyId,
        IReadOnlyList<ulong> materialUids,
        ItemChanges changes)
    {
        var recipe = registry.Recipe(loftyId);
        if (recipe is null)
        {
            return new((int)PacketError.ItemCannotMakeLofty);
        }

        if (!InAllowedStage(characterId, recipe))
        {
            return new((int)PacketError.ItemCannotMakeLoftyStage);
        }

        var materials = await MaterialsAsync(characterId, materialUids);
        if (materials is null)
        {
            return new((int)PacketError.ItemDiffMaterialCount);
        }

        var materialError = await CheckMaterialsAsync(characterId, recipe, materials);
        if (materialError != 0)
        {
            return new(materialError);
        }

        var center = materials[CenterSlot];
        var sides = materials
            .Where(material => material != center)
            .Select(material => ((ulong)material.Id, 1));
        var exclude = materials.Select(material => material.Id).ToList();

        var charged = await itemOps.ChargeAsync(characterId, changes, recipe.Items, recipe.Costs, sides, exclude);
        if (charged != ItemOpsService.Ok)
        {
            return new(ChargeErrors.ToPacketError(charged));
        }

        if (!rolls.Chance(SuccessRate(materials)))
        {
            return new(0, SublimationResult.Failure, center);
        }

        await itemOps.ChargeAsync(characterId, changes, uids: [((ulong)center.Id, 1)]);

        var result = rolls.Chance(recipe.GreatSuccessRate) ? SublimationResult.GreatSuccess : SublimationResult.Success;
        var reward = await GiveRewardAsync(characterId, recipe, materials, changes);

        return new(0, result, reward);
    }

    public Task SaveAsync() => itemOps.SaveAsync();

    private bool InAllowedStage(long characterId, SublimationRecipe recipe)
    {
        if (recipe.Stages.Count == 0)
        {
            return true;
        }

        var player = world.Find(characterId);

        return player is not null && recipe.Stages.Contains(player.StageId);
    }

    /// <summary>The three requested materials in slot order; null unless there are exactly three distinct owned items.</summary>
    private async Task<List<InventoryItem>?> MaterialsAsync(long characterId, IReadOnlyList<ulong> materialUids)
    {
        if (materialUids.Count != MaterialCount || materialUids.Distinct().Count() != MaterialCount)
        {
            return null;
        }

        var materials = new List<InventoryItem>();

        foreach (var uid in materialUids)
        {
            if (await itemOps.FindAsync(characterId, uid) is not { } item)
            {
                return null;
            }

            materials.Add(item);
        }

        return materials;
    }

    /// <summary>0, or the error for the first material that does not fit its slot or cannot be used up.</summary>
    private async Task<int> CheckMaterialsAsync(long characterId, SublimationRecipe recipe, List<InventoryItem> materials)
    {
        var slotted = new HashSet<long>();

        foreach (var kind in SlottingKinds)
        {
            var bindings = await growth.BindingsAsync(characterId, kind);
            slotted.UnionWith(bindings.Select(binding => binding.Value));
        }

        for (var i = 0; i < materials.Count; i++)
        {
            var material = materials[i];

            if (material.IsEquipped || slotted.Contains(material.Id))
            {
                return (int)PacketError.ItemEquipNotUseMeterial;
            }

            if (material.IsLocked)
            {
                return (int)PacketError.ItemLockItem;
            }

            var slotError = SlotError(recipe.Slots[i], material);
            if (slotError != 0)
            {
                return slotError;
            }
        }

        return 0;
    }

    private int SlotError(SublimationSlot slot, InventoryItem material)
    {
        var definition = itemOps.Def(material.ItemIndex);
        if (definition is null)
        {
            return (int)PacketError.ItemNotExistsMaterialItem;
        }

        if (definition.Int("Grade") != slot.Grade)
        {
            return (int)PacketError.ItemMaterialGradeError;
        }

        if (definition.Int("Tier") != slot.Tier)
        {
            return (int)PacketError.ItemMaterialTierError;
        }

        if (definition.Int("MainType") != slot.MainType)
        {
            return (int)PacketError.ItemMaterialMainTypeError;
        }

        return slot.SubTypes.Contains(definition.Int("SubType")) ? 0 : (int)PacketError.ItemMaterialSubTypeError;
    }

    /// <summary>The sum of the materials' individual success rates.</summary>
    private long SuccessRate(List<InventoryItem> materials)
    {
        return materials.Sum(material => itemOps.Def(material.ItemIndex) is { } definition
            ? registry.MaterialRate(definition, material.TranceStep)
            : 0L);
    }

    private async Task<InventoryItem?> GiveRewardAsync(
        long characterId,
        SublimationRecipe recipe,
        List<InventoryItem> materials,
        ItemChanges changes)
    {
        var rewards = registry.Rewards(recipe.RewardGroup);
        var favoured = materials
            .Select(material => registry.MatchedReward(itemOps.UseIdOf(material.ItemIndex)))
            .ToList();

        var picked = rolls.Pick(rewards, reward =>
            reward.Weight + (reward.MatchBonus * favoured.Count(useId => useId == reward.UseId)));
        if (picked < 0)
        {
            return null;
        }

        var tradable = rolls.Chance(recipe.TradableRewardRate);
        var itemId = RewardItem(rewards[picked].UseId, tradable);

        return await itemOps.GiveItemAsync(characterId, itemId, rewards[picked].Count, changes);
    }

    /// <summary>The item of a reward use id: its tradable or non-tradable variant, else whichever exists.</summary>
    private int RewardItem(int useId, bool tradable)
    {
        var variants = itemUses.ItemsFor(useId)
            .Where(itemId => itemOps.Def(itemId) is not null)
            .OrderBy(itemId => (itemOps.Def(itemId)!.Int("TradeType") == TradableType) == tradable ? 0 : 1)
            .ToList();

        return variants.Count > 0 ? variants[0] : useId;
    }
}
