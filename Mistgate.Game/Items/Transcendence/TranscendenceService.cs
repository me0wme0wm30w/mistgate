using Mistgate.Domain.Growth;
using Mistgate.Domain.Items;
using Mistgate.Game.Growth;
using Mistgate.Game.Rolls;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.Items.Transcendence;

/// <summary>
/// Special enhancement (trance) of magic stones (ITEM_TYPE 8), mystical pieces (21) and spirit treasures (17/2, spirit
/// gear), by the item's ITEM.TranceGroup steps in ITEM_TRANSCENDENCE_DEFINE (one table and one help text cover all
/// three: "special enhancement may fail from stage 1"):
/// <list type="bullet">
/// <item>The next step's ReqItemUseId x ReqItemValue (the grade's special enhancement stone) and ReqCost currencies
/// are paid on every attempt; the client may name the stone stack it chose (material_itemuid).</item>
/// <item>Optionally (use_item_add_rate) ChooseItemUseId x ChooseItemValue is used as well and adds
/// ChooseItemAddRatioPer to the success rate (the item text: "raises the success chance by a further 10%").</item>
/// <item>One roll out of 100000: below TranceSuccessRatio (+ the bonus) the step rises; the next TranceDestroyRatio
/// is a great failure that destroys the item (it leaves the deck or spirit slot holding it) and leaves each
/// TranceFailItem with its ratio, in a count from its min to max; anything else is a failure that keeps the item as it
/// was ("when special enhancement fails the target item is kept, upon great failure it is destroyed").</item>
/// <item>The last listed step of the group is the maximum. The step's stats come from ITEM_MAGICSTONE_TRANCE,
/// ITEM_MYSTICALPIECE_TRANCE and ITEM_SP_TREASURE_TRANCE (see the stat pipeline).</item>
/// </list>
/// </summary>
public sealed class TranscendenceService(
    ItemOpsService itemOps,
    TranscendenceRegistry registry,
    GrowthRollRegistry rolls,
    GrowthService growth)
{
    private const int MagicStoneMainType = 8;
    private const int MysticalPieceMainType = 21;
    private const int SpiritTreasureMainType = 17;
    private const int SpiritTreasureSubType = 2;

    /// <summary>One special enhancement attempt.</summary>
    public async Task<TranscendenceOutcome> TranscendAsync(
        long characterId,
        TranscendenceRequest request,
        ItemChanges changes)
    {
        var item = await itemOps.FindAsync(characterId, request.ItemUid);
        var definition = item is null ? null : itemOps.Def(item.ItemIndex);
        if (item is null || definition is null || !IsTarget(definition, request.Target))
        {
            return new(WrongItemError(request.Target));
        }

        if (request.Target == TranscendenceTarget.SpiritTreasure && request.PetTid != 0)
        {
            var binding = await growth.BindingAsync(characterId, BindingKind.PetEquip, request.PetTid, request.SlotId);
            if (binding is null || binding.Value != item.Id)
            {
                return new((int)PacketError.ItemNotExistsTranceItem);
            }
        }

        return await TranscendAsync(characterId, item, definition, request, changes);
    }

    public Task SaveAsync() => itemOps.SaveAsync();

    /// <summary>The kind of an owned item for special enhancement, null when it is none of them.</summary>
    public async Task<TranscendenceTarget?> TargetOfAsync(long characterId, ulong itemUid)
    {
        var item = await itemOps.FindAsync(characterId, itemUid);
        var definition = item is null ? null : itemOps.Def(item.ItemIndex);
        if (definition is null)
        {
            return null;
        }

        return Enum.GetValues<TranscendenceTarget>().Cast<TranscendenceTarget?>()
            .FirstOrDefault(target => IsTarget(definition, target!.Value));
    }

    private static bool IsTarget(CsvRow definition, TranscendenceTarget target)
    {
        int mainType = definition.Int("MainType");
        bool kind = target switch
        {
            TranscendenceTarget.MagicStone => mainType == MagicStoneMainType,
            TranscendenceTarget.MysticalPiece => mainType == MysticalPieceMainType,
            _ => mainType == SpiritTreasureMainType && definition.Int("SubType") == SpiritTreasureSubType,
        };

        return kind && definition.Int("TranceGroup") > 0;
    }

    private static int WrongItemError(TranscendenceTarget target)
    {
        return target == TranscendenceTarget.MagicStone
            ? (int)PacketError.ItemNotMagicstoneTranceItem
            : (int)PacketError.ItemNotExistsTranceItem;
    }

    /// <summary>The bindings that can hold an item of <paramref name="target"/> (a destroyed item leaves them).</summary>
    private static BindingKind[] HoldingKinds(TranscendenceTarget target) => target switch
    {
        TranscendenceTarget.MagicStone => [BindingKind.MagicStone, BindingKind.MagicStoneDeck],
        TranscendenceTarget.MysticalPiece => [BindingKind.MysticalPieceDeck],
        _ => [BindingKind.PetEquip],
    };

    private async Task<TranscendenceOutcome> TranscendAsync(
        long characterId,
        InventoryItem item,
        CsvRow definition,
        TranscendenceRequest request,
        ItemChanges changes)
    {
        if (item.IsLocked)
        {
            return new((int)PacketError.ItemLockTranceItem, Item: item);
        }

        var step = registry.Step(definition.Int("TranceGroup"), item.TranceStep + 1);
        if (step is null)
        {
            return new((int)PacketError.ItemTranceItemMaxLevel, Item: item);
        }

        var readyError = await ReadyErrorAsync(characterId, step, request.MaterialUid);
        if (readyError != 0)
        {
            return new(readyError, Item: item);
        }

        var chargeError = await ChargeStepAsync(characterId, item, step, request, changes);
        if (chargeError != 0)
        {
            return new(chargeError, Item: item);
        }

        var successRate = step.SuccessRate + (request.UseBooster ? step.BoosterRate : 0);
        var roll = rolls.Roll();

        if (roll < successRate)
        {
            item.TranceStep = step.Step;

            return new(0, TranscendenceResult.Success, item);
        }

        if (roll < successRate + step.DestroyRate)
        {
            return await DestroyAsync(characterId, item, step, request.Target, changes);
        }

        return new(0, TranscendenceResult.Failure, item);
    }

    /// <summary>
    /// Pays the step: the stone stack the client named first, the rest of the stones (and the booster) from any stacks,
    /// and the currencies. 0 or the packet error.
    /// </summary>
    private async Task<int> ChargeStepAsync(
        long characterId,
        InventoryItem item,
        TranscendenceStep step,
        TranscendenceRequest request,
        ItemChanges changes)
    {
        var named = request.MaterialUid == 0 ? null : await itemOps.FindAsync(characterId, request.MaterialUid);
        var fromNamed = named is null || named.IsLocked ? 0 : Math.Min(named.StackCount, step.RequiredCount);

        List<(ulong Uid, int Count)> namedStacks = fromNamed > 0 ? [(request.MaterialUid, fromNamed)] : [];
        List<(int Id, long Count)> materials = [(step.RequiredUseId, step.RequiredCount - fromNamed)];
        if (request.UseBooster)
        {
            materials.Add((step.BoosterUseId, step.BoosterCount));
        }

        var charged = await itemOps.ChargeAsync(characterId, changes, materials, step.Costs, namedStacks, [item.Id]);

        return ChargeErrors.ToPacketError(charged);
    }

    /// <summary>
    /// 0 when the attempt can go ahead: the stone stack the client named (if any) is one, and the bag has room for
    /// whatever a great failure leaves behind.
    /// </summary>
    private async Task<int> ReadyErrorAsync(long characterId, TranscendenceStep step, ulong materialUid)
    {
        if (materialUid != 0)
        {
            var stone = await itemOps.FindAsync(characterId, materialUid);
            if (stone is null || !itemOps.Matches(stone, step.RequiredUseId))
            {
                return (int)PacketError.ItemNotExistsTranceMaterialItem;
            }
        }

        var backpack = new BackpackSpace(itemOps.Db);
        var newStacks = 0;

        foreach (var reward in step.FailRewards.DistinctBy(reward => reward.ItemId))
        {
            if (!itemOps.Inv.IsStackable(reward.ItemId) || !await backpack.HasStackAsync(characterId, reward.ItemId))
            {
                newStacks++;
            }
        }

        return await backpack.FreeSlotsAsync(characterId) < newStacks ? (int)PacketError.ItemTranceFailFullInven : 0;
    }

    /// <summary>A great failure: the item leaves its slots and the bag, and its pieces are rolled.</summary>
    private async Task<TranscendenceOutcome> DestroyAsync(
        long characterId,
        InventoryItem item,
        TranscendenceStep step,
        TranscendenceTarget target,
        ItemChanges changes)
    {
        foreach (var kind in HoldingKinds(target))
        {
            await growth.UnbindValueAsync(characterId, kind, item.Id);
        }

        itemOps.Inv.Delete(item);
        changes.Deleted.Add((ulong)item.Id);

        var pieces = new List<InventoryItem>();

        foreach (var reward in step.FailRewards)
        {
            if (!rolls.Chance(reward.Rate))
            {
                continue;
            }

            var count = rolls.Between(Math.Max(1, reward.Min), reward.Max);
            if (await itemOps.GiveItemAsync(characterId, reward.ItemId, count, changes) is { } piece)
            {
                pieces.Add(piece);
            }
        }

        return new(0, TranscendenceResult.GreatFailure, DestroyedUid: item.Id, Pieces: pieces);
    }
}
