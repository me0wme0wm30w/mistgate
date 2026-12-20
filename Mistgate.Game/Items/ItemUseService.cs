using Microsoft.Extensions.DependencyInjection;
using Mistgate.Domain.Growth;
using Mistgate.Domain.Items;
using Mistgate.Game.Buffs;
using Mistgate.Game.Combat;
using Mistgate.Game.Costs;
using Mistgate.Game.Growth;
using Mistgate.Game.Quests.Requests;
using Mistgate.Game.Stats;
using Mistgate.Game.World;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Game.Items;

/// <summary>
/// Effects of CLIENT_GAME_USE_ITEM for everything that is not a box / return scroll (those stay in UseItemHandler):
///  - buff items (ITEM.BuffId: HP / MP potions, Divine Water, Healing Tonic, Advancement Remedies, Craftsman's
///    Benediction, elixirs...): the buffs attach to the user (heals / MP happen through their buff effects);
///  - Vigor recharge (CHARACTER_EXPBOOSTER_ITEM): seconds added to the exp booster, refused when it is full;
///  - Inner Force Pill (SYSTEM_DATA.ForceReflowCureUseId): removes the force reflow debuff
///    (SYSTEM_DATA.ForceReflowDebuff);
///  - bag expansion tickets (INVENTORY_EXTEND_ITEM, backpack): ExtendSlotCost slots, up to
///    INVENTORY_EXTEND.InventoryMaxCount;
///  - request books (an ITEM.UseId a request quest's open condition names): reading one makes those requests known.
/// Checks, in order: dead (ITEM_CANNOT_USED_DEAD), ITEM.ReqClassLevel / ClassId, the item's own cooldown (ITEM.CoolTime
/// per ITEM.UseId group) and the sub-type cooldown (ITEM_SUBCOOLTIME.SubCoolTime), the use count
/// (ITEM_SUBCOOLTIME.MultipleUseMax). GAME_CLIENT_FAILED_TO_USE_ITEM carries no reason, so the PacketError is only
/// logged.
/// </summary>
public sealed class ItemUseService(
    ItemOpsService itemOps,
    BuffRegistry buffs,
    WorldService world,
    ExpBoosterRegistry booster,
    GrowthService growth,
    ItemCooldownRegistry cooldowns,
    RequestQuestRegistry requests,
    GameTables data)
{
    /// <summary>INVENTORY_EXTEND(_ITEM).InventoryType of the backpack.</summary>
    private const int BackpackInventoryType = 1;

    /// <summary>Bag size cap when INVENTORY_EXTEND has none.</summary>
    private const int DefaultBagMaxCount = 999;

    private const int DivineWaterMainType = 6;
    private const int DivineWaterSubType = 28;

    /// <summary>STATUS DecreaseDivineWaterCoolTime (milliseconds).</summary>
    private const int DecreaseDivineWaterCoolTimeStat = 168;

    private CsvRow? System => data.Table("SYSTEM_DATA").Rows.FirstOrDefault();

    public static int[] BuffIds(CsvRow definition)
    {
        return BuffDataRegistry.Ints(definition["BuffId"]).Where(buffId => buffId > 0).ToArray();
    }

    public ItemUseKind KindOf(CsvRow definition)
    {
        var useId = definition.Int("UseId");
        var itemId = definition.Int("ItemId");
        var system = System;

        if (BuffIds(definition).Length > 0)
        {
            return ItemUseKind.Buff;
        }

        if (booster.ChargeOf(itemId) > 0)
        {
            return ItemUseKind.Vigor;
        }

        if (system is not null && useId > 0 && useId == system.Int("ForceReflowCureUseId"))
        {
            return ItemUseKind.ForceCure;
        }

        if (system is not null && itemId == system.Int("ServerVisitLifeChargeItemId"))
        {
            return ItemUseKind.ExpeditionLife;
        }

        if (useId > 0 && requests.WaitingFor(RequestOpenCondition.ItemUsed, useId).Count > 0)
        {
            return ItemUseKind.RevealRequest;
        }

        return BagExtendRow(useId) is not null ? ItemUseKind.BagExtend : ItemUseKind.None;
    }

    /// <summary>
    /// How many of the requested <paramref name="count"/> may be used at once (MultipleUseMax, 1 when not listed).
    /// </summary>
    public int UsableCount(CsvRow definition, int count)
    {
        var multipleUseMax = SubCoolRow(definition)?.Int("MultipleUseMax") ?? 0;
        var max = multipleUseMax > 0 ? multipleUseMax : 1;

        return Math.Clamp(count, 1, max);
    }

    /// <summary>Validate a use (0 = ok, else a PacketError). Does not change anything.</summary>
    public async Task<int> CheckAsync(
        long characterId,
        InventoryItem item,
        CsvRow definition,
        ItemUseKind kind,
        int count)
    {
        var player = world.Find(characterId);

        var requirementError = await CheckUserAsync(characterId, player, definition);
        if (requirementError != 0)
        {
            return requirementError;
        }

        await RestoreAsync(characterId);

        if (cooldowns.EndOf(characterId, ItemCooldownRegistry.UseKey(UseGroup(definition))) is not null)
        {
            return (int)PacketError.ItemUseFailNotEndItemCooltime;
        }

        if (cooldowns.EndOf(characterId, SubCooldownKey(definition)) is not null)
        {
            return (int)PacketError.ItemUseFailNotEndItemSubcooltime;
        }

        return await CheckKindAsync(characterId, player, definition, kind);
    }

    /// <summary>
    /// Apply a validated use of <paramref name="count"/> items (already paid) and start the cooldowns.
    /// </summary>
    public async Task ApplyAsync(PacketContext ctx, long characterId, CsvRow definition, ItemUseKind kind, int count)
    {
        StartCooldowns(characterId, definition);

        switch (kind)
        {
            case ItemUseKind.Buff:
                await AttachBuffsAsync(characterId, definition, count);
                break;

            case ItemUseKind.Vigor:
                await booster.ChargeAsync(
                    characterId,
                    booster.ChargeOf(definition.Int("ItemId")) * count,
                    fromItem: true);
                break;

            case ItemUseKind.ForceCure:
                await buffs.DetachAsync(BuffRegistry.Player(characterId), ForceReflowDebuff);
                break;

            case ItemUseKind.BagExtend:
                await ExtendBagAsync(ctx, characterId, definition, count);
                break;

            case ItemUseKind.RevealRequest:
                var discovery = ctx.Services.GetRequiredService<RequestDiscoveryService>();
                await discovery.OnEventAsync(ctx, characterId, RequestOpenCondition.ItemUsed, definition.Int("UseId"));
                break;
        }
    }

    /// <summary>
    /// Seed the cooldowns from the stored last-use times (after a relog the in-memory registry is empty).
    /// </summary>
    public async Task RestoreAsync(long characterId)
    {
        var items = await itemOps.Inv.ListAsync(characterId);

        foreach (var item in items.Where(item => item.LastUsedTime > 0))
        {
            var definition = itemOps.Def(item.ItemIndex);
            if (definition is null || !HasCooldown(definition))
            {
                continue;
            }

            var usedAt = DateTimeOffset.FromUnixTimeSeconds(item.LastUsedTime).UtcDateTime;

            var useKey = ItemCooldownRegistry.UseKey(UseGroup(definition));

            cooldowns.Restore(characterId, useKey, usedAt, ItemCooldown(characterId, definition));
            cooldowns.Restore(characterId, SubCooldownKey(definition), usedAt, SubCooldown(definition));
        }
    }

    private int ForceReflowDebuff => System?.Int("ForceReflowDebuff") ?? 0;

    /// <summary>ITEM_SUBCOOLTIME row of a consumable sub type (MainType 6 / 10 consumables).</summary>
    private CsvRow? SubCoolRow(CsvRow definition) =>
        data.Table("ITEM_SUBCOOLTIME").Find("ItemSubType", definition.Int("SubType"));

    private CsvRow? BagExtendRow(int useId)
    {
        return data.Table("INVENTORY_EXTEND_ITEM").Rows.FirstOrDefault(row =>
            row.Int("ExtendItemUseId") == useId && row.Int("InventoryType") == BackpackInventoryType);
    }

    private async Task<int> CheckUserAsync(long characterId, PlayerEntity? player, CsvRow definition)
    {
        var character = await itemOps.CharacterAsync(characterId);
        if (character is null)
        {
            return (int)PacketError.CommonNotExistsCharacter;
        }

        if (player is { Hp: <= 0 })
        {
            return (int)PacketError.ItemCannotUsedDead;
        }

        if (definition.Int("ReqClassLevel") > character.Level)
        {
            return (int)PacketError.ItemNotUseNotEnoughLevel;
        }

        var requiredClass = definition.Int("ClassId");
        if (requiredClass > 0 && requiredClass != character.ClassId)
        {
            return (int)PacketError.ItemNotUseTypeItem;
        }

        return 0;
    }

    private async Task<int> CheckKindAsync(long characterId, PlayerEntity? player, CsvRow definition, ItemUseKind kind)
    {
        switch (kind)
        {
            case ItemUseKind.Buff:
                if (BuffIds(definition).All(buffId => buffs.Data.Def(buffId) is null))
                {
                    return (int)PacketError.ItemUnavilableBuff;
                }

                return player is null ? (int)PacketError.ItemCannotUsedStage : 0;

            case ItemUseKind.Vigor:
                var boosterLeft = await booster.LeftAsync(characterId);
                return boosterLeft >= booster.MaxSeconds ? (int)PacketError.ItemUseFailExpBoosterTimeFull : 0;

            case ItemUseKind.ForceCure:
                var hasDebuff = buffs.Has(BuffRegistry.Player(characterId), ForceReflowDebuff);
                return hasDebuff ? 0 : (int)PacketError.ItemNotUseTypeItem;

            case ItemUseKind.ExpeditionLife:
                return (int)PacketError.ItemUseServerExpeditionNotStarting;

            case ItemUseKind.BagExtend:
                var (_, room) = await BagRoomAsync(characterId);
                return room <= 0 ? (int)PacketError.ItemNotUseTypeItem : 0;

            case ItemUseKind.RevealRequest:
                return 0;

            default:
                return (int)PacketError.ItemNotUseTypeItem;
        }
    }

    private async Task AttachBuffsAsync(long characterId, CsvRow definition, int count)
    {
        var target = BuffRegistry.Player(characterId);
        var attackPower = buffs.LastStats(characterId) is { } stats
            ? Math.Max(stats.PhysicalAttack, stats.MagicAttack)
            : 0;
        var caster = new BuffCaster(EntityTypes.User, (ulong)characterId, attackPower);

        for (var use = 0; use < count; use++)
        {
            foreach (var buffId in BuffIds(definition))
            {
                await buffs.AttachAsync(target, buffId, 1, caster, roll: false);
            }
        }
    }

    /// <summary>Item cooldown group: ITEM.UseId (bound / unbound variants share it), else the item id.</summary>
    private static int UseGroup(CsvRow definition)
    {
        var useId = definition.Int("UseId");

        return useId > 0 ? useId : definition.Int("ItemId");
    }

    private static long SubCooldownKey(CsvRow definition)
    {
        return ItemCooldownRegistry.SubKey(definition.Int("MainType"), definition.Int("SubType"));
    }

    private bool HasCooldown(CsvRow definition)
    {
        return definition.Long("CoolTime") > 0 || SubCooldown(definition) > TimeSpan.Zero;
    }

    private TimeSpan ItemCooldown(long characterId, CsvRow definition)
    {
        var milliseconds = definition.Long("CoolTime");

        var isDivineWater = definition.Int("MainType") == DivineWaterMainType
            && definition.Int("SubType") == DivineWaterSubType;
        if (isDivineWater && buffs.LastStats(characterId) is { } stats)
        {
            milliseconds -= stats.Get(DecreaseDivineWaterCoolTimeStat);
        }

        return TimeSpan.FromMilliseconds(Math.Max(0, milliseconds));
    }

    private TimeSpan SubCooldown(CsvRow definition)
    {
        var milliseconds = SubCoolRow(definition)?.Long("SubCoolTime") ?? 0;

        return TimeSpan.FromMilliseconds(Math.Max(0, milliseconds));
    }

    private void StartCooldowns(long characterId, CsvRow definition)
    {
        cooldowns.Start(
            characterId,
            ItemCooldownRegistry.UseKey(UseGroup(definition)),
            ItemCooldown(characterId, definition));
        cooldowns.Start(characterId, SubCooldownKey(definition), SubCooldown(definition));
    }

    private async Task<(CharacterGrowth Growth, int Room)> BagRoomAsync(long characterId)
    {
        var extension = await growth.GetAsync(characterId, GrowthKind.InvenExtend, 1);
        var limits = data.Table("INVENTORY_EXTEND").Where("InventoryType", BackpackInventoryType).FirstOrDefault();

        var maxCount = limits?.Int("InventoryMaxCount") ?? 0;
        var capacity = maxCount > 0 ? maxCount : DefaultBagMaxCount;

        return (extension, capacity - InventoryCapacity.BaseSlots - extension.Level);
    }

    private async Task ExtendBagAsync(PacketContext ctx, long characterId, CsvRow definition, int count)
    {
        var useId = definition.Int("UseId");
        var ticket = BagExtendRow(useId)
            ?? throw new InvalidOperationException($"No backpack INVENTORY_EXTEND_ITEM row for use id {useId}");

        var (extension, room) = await BagRoomAsync(characterId);
        var slotsPerTicket = ticket.Int("ExtendSlotCost") * Math.Max(1, ticket.Int("ExtendValue"));
        var added = Math.Clamp(slotsPerTicket * count, 0, Math.Max(0, room));

        extension.Level += added;
        await itemOps.SaveAsync();

        var reply = new _packet_s_buyInven
        {
            BuyCount = added,
            MaxInvenCount = InventoryCapacity.BaseSlots + extension.Level,
        };

        await ctx.SendAsync(PacketType.GameClientBuyInven, reply);
    }
}
