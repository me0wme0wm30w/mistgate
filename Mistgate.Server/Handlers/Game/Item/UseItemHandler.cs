using Mistgate.Domain.Items;
using Mistgate.Game.Achievements;
using Mistgate.Game;
using Mistgate.Game.Items;
using Mistgate.Game.Warp;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_USE_ITEM {use_item_uid, use_item_count, is_inven_use, select_get_id}.
///  - boxes open into their ITEM_PACKAGE / ITEM_RANDOM_GET / ITEM_SELECT_GET contents (RANDOM_BOX_ITEM_* or
///    SELECT_ITEM_BOX_* burst);
///  - the return scroll (MainType 6 / SubType 22) warps back to the stage's return town / out of an instance;
///  - effect items (potions, buff elixirs, vigor, force cure, bag tickets; ItemUseService) are checked first (dead, level,
///    class, item / sub-type cooldown), then spent and applied;
///  - the Fast Travel Scroll (SubType 21) is spent by map teleports (WarpUserHandler), other items have no use effect.
/// The spent stack goes out as GAME_CLIENT_CHANGE_ITEM_STACK (with the last-use time that drives the client cooldown).
/// Failure -> GAME_CLIENT_FAILED_TO_USE_ITEM.
/// </summary>
[Packet(PacketType.ClientGameUseItem)]
public sealed class UseItemHandler(ItemOpsService itemOps, WarpService warps, ItemUseService use, PlayDataService playData)
    : PacketHandler<CLIENT_GAME_USE_ITEM>
{
    /// <summary>
    /// ITEM.SubType of the return scroll (MainType 6); 21 is the teleport scroll, spent by map teleports (WarpUserHandler).
    /// </summary>
    public const int ReturnScrollSubType = 22;
    public const int TeleportScrollSubType = 21;

    private const int ScrollMainType = 6;
    private const int SelectBoxType = 3;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_USE_ITEM req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        int count = Math.Max(1, req.UseItemCount);
        var item = await itemOps.FindAsync(characterId, req.UseItemUid);
        var definition = item is null ? null : itemOps.Def(item.ItemIndex);
        if (item is null || definition is null || item.IsEquipped || item.StackCount < count)
        {
            await FailAsync(ctx, req, PacketError.ItemNotExistItem);
            return;
        }

        // A box without contents is not usable as a box.
        int boxType = definition.Int("OpenboxRewardId") > 0 ? definition.Int("OpenboxRewardType") : 0;
        bool isReturnScroll = IsScroll(definition, ReturnScrollSubType);
        var kind = boxType > 0 || isReturnScroll ? ItemUseKind.None : use.KindOf(definition);

        if (boxType == 0 && !isReturnScroll)
        {
            var (error, usableCount) = await CheckEffectItemAsync(characterId, item, definition, kind, count);
            if (error != 0)
            {
                await FailAsync(ctx, req, (PacketError)error);
                return;
            }

            count = usableCount;
        }

        var changes = new ItemChanges();
        var character = await itemOps.CharacterAsync(characterId);
        if (await itemOps.ChargeAsync(characterId, changes, uids: [(req.UseItemUid, count)]) != ItemOpsService.Ok)
        {
            await FailAsync(ctx, req, PacketError.ItemUseCountSmallCount);
            return;
        }

        item.LastUsedTime = UnixTime.Now;
        bool openedBox = boxType > 0
            && await itemOps.OpenBoxAsync(characterId, character?.ClassId ?? 1, definition, count, req.SelectGetId, changes);
        await itemOps.SaveAsync();

        if (openedBox)
        {
            await SendBoxContentsAsync(ctx, changes, boxType, count);
            return;
        }

        await SendSpentStacksAsync(ctx, req, item, changes);

        if (isReturnScroll && character is not null)
        {
            // Back to the stage's return town, or out of an instance to the saved escape position.
            await warps.WarpAsync(ctx, warps.Return(character.Location.StageId, character.ClassId));
        }
        else if (kind != ItemUseKind.None)
        {
            await ApplyEffectAsync(ctx, characterId, definition, kind, count);
        }
    }

    /// <summary>The item's effect, and the use on the item use play-data counters by its main and sub type.</summary>
    private async Task ApplyEffectAsync(PacketContext ctx, long characterId, CsvRow definition, ItemUseKind kind, int count)
    {
        await use.ApplyAsync(ctx, characterId, definition, kind, count);

        var used = PlayDataEvents.ItemUsed(definition.Int("MainType"), definition.Int("SubType"));
        await playData.RecordAsync(ctx, characterId, used, count);
    }

    private async Task SendBoxContentsAsync(PacketContext ctx, ItemChanges changes, int boxType, int count)
    {
        var items = itemOps.Views(changes);
        if (boxType == SelectBoxType)
        {
            await SendSelectBoxAsync(ctx, changes, items, count);
        }
        else
        {
            await SendRandomBoxAsync(ctx, changes, items);
        }
    }

    /// <summary>
    /// Effect items (not boxes / return scroll): usable kind (the teleport scroll is spent by map teleports only), the count
    /// that may be used at once, then ItemUseService's checks. Returns (PacketError or 0, usable count).
    /// </summary>
    private async Task<(int Error, int Count)> CheckEffectItemAsync(
        long characterId,
        InventoryItem item,
        CsvRow definition,
        ItemUseKind kind,
        int count)
    {
        bool isTeleportScroll = IsScroll(definition, TeleportScrollSubType);
        if (kind == ItemUseKind.None || isTeleportScroll)
        {
            return ((int)PacketError.ItemNotUseTypeItem, count);
        }

        count = use.UsableCount(definition, count);

        return (await use.CheckAsync(characterId, item, definition, kind, count), count);
    }

    private static bool IsScroll(CsvRow definition, int subType) =>
        definition.Int("MainType") == ScrollMainType && definition.Int("SubType") == subType;

    /// <summary>The spent stacks, stamped with the last-use time that drives the client cooldown.</summary>
    private static async Task SendSpentStacksAsync(
        PacketContext ctx,
        CLIENT_GAME_USE_ITEM req,
        InventoryItem item,
        ItemChanges changes)
    {
        foreach (var stack in changes.Stacks)
        {
            stack.ItemLastusedtime = item.LastUsedTime;
            await ctx.SendAsync(PacketType.GameClientChangeItemStack, new _packet_s_change_item_stack
            {
                ItemInfo = stack,
                IsInvenUse = req.IsInvenUse,
            });
        }
    }

    /// <summary>SELECT_ITEM_BOX_START / _DATA / _END: the chosen contents of a select box.</summary>
    private static async Task SendSelectBoxAsync(
        PacketContext ctx,
        ItemChanges changes,
        List<_character_inven_item> items,
        int count)
    {
        var start = new GAME_CLIENT_SELECT_ITEM_BOX_START { Result = 0, UseSelectItemBoxCount = count };
        start.DeleteItem.AddRange(changes.Stacks);
        start.CostInfos.AddRange(changes.Costs);
        await ctx.SendAsync(PacketType.GameClientSelectItemBoxStart, start);

        var data = new GAME_CLIENT_SELECT_ITEM_BOX_DATA();
        data.UpdateItems.AddRange(items);
        await ctx.SendAsync(PacketType.GameClientSelectItemBoxData, data);

        await ctx.SendAsync(PacketType.GameClientSelectItemBoxEnd, new GAME_CLIENT_SELECT_ITEM_BOX_END());
    }

    /// <summary>RANDOM_BOX_ITEM_START / _DATA / _END: what a package / random box gave.</summary>
    private static async Task SendRandomBoxAsync(PacketContext ctx, ItemChanges changes, List<_character_inven_item> items)
    {
        var start = new GAME_CLIENT_RANDOM_BOX_ITEM_START { Result = 0 };
        start.DeleteItem.AddRange(changes.Stacks);
        start.CostInfos.AddRange(changes.Costs);
        start.RewardCostInfos.AddRange(changes.Costs.Select(cost => new _reward_cost_info
        {
            CostType = cost.CostSubType,
            Value = cost.CurrentValue,
        }));
        var grantedItems = changes.Granted.Select(granted => ItemOpsService.Simple(granted, granted.StackCount));
        start.RewardItemIndex.AddRange(grantedItems);
        await ctx.SendAsync(PacketType.GameClientRandomBoxItemStart, start);

        var data = new GAME_CLIENT_RANDOM_BOX_ITEM_DATA();
        data.UpdateItems.AddRange(items);
        await ctx.SendAsync(PacketType.GameClientRandomBoxItemData, data);

        await ctx.SendAsync(PacketType.GameClientRandomBoxItemEnd, new GAME_CLIENT_RANDOM_BOX_ITEM_END());
    }

    private static async Task FailAsync(PacketContext ctx, CLIENT_GAME_USE_ITEM req, PacketError why)
    {
        ctx.Log.LogInformation("use item {Uid} refused: {Error}", req.UseItemUid, why);

        var reply = new GAME_CLIENT_FAILED_TO_USE_ITEM { UseItemUid = req.UseItemUid };
        await ctx.SendAsync(PacketType.GameClientFailedToUseItem, reply);
    }
}
