using Mistgate.Game.Costs;
using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Item;

/// <summary>
/// CLIENT_GAME_ITEM_COOLTIME -> GAME_CLIENT_ITEM_COOLTIME: running cooldowns per item sub type: the later of the item's own
/// cooldown (last use + ITEM.CoolTime) and the sub-type cooldown (ITEM_SUBCOOLTIME.SubCoolTime), from the live registry
/// (ItemCooldownRegistry) seeded with the stored last-use times.
/// </summary>
[Packet(PacketType.ClientGameItemCooltime)]
public sealed class ItemCooltimeHandler(ItemOpsService itemOps, ItemUseService use, ItemCooldownRegistry cooldowns)
    : PacketHandler<CLIENT_GAME_ITEM_COOLTIME>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_ITEM_COOLTIME req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        await use.RestoreAsync(characterId);

        var now = DateTime.UtcNow;
        var endsBySubType = await CooldownEndsAsync(characterId, now);

        var reply = new GAME_CLIENT_ITEM_COOLTIME();
        foreach (var (subType, end) in endsBySubType)
        {
            reply.CooltimeList.Add(new _item_cooltime_data
            {
                ItemSubType = subType,
                EndTime = new DateTimeOffset(end).ToUnixTimeSeconds(),
                ItemRemainCooltime = (long)(end - now).TotalMilliseconds,
            });
        }

        await ctx.SendAsync(PacketType.GameClientItemCooltime, reply);
    }

    /// <summary>The latest still-running cooldown end per item sub type.</summary>
    private async Task<Dictionary<int, DateTime>> CooldownEndsAsync(long characterId, DateTime now)
    {
        var ends = new Dictionary<int, DateTime>();

        void KeepLatest(int subType, DateTime end)
        {
            if (end <= now)
            {
                return;
            }

            if (!ends.TryGetValue(subType, out var known) || known < end)
            {
                ends[subType] = end;
            }
        }

        foreach (var (_, subType, end) in cooldowns.SubCooldowns(characterId))
        {
            KeepLatest(subType, end);
        }

        var usedItems = (await itemOps.Inv.ListAsync(characterId)).Where(item => item.LastUsedTime > 0);
        foreach (var item in usedItems)
        {
            if (itemOps.Def(item.ItemIndex) is not { } definition)
            {
                continue;
            }

            var useId = definition.Int("UseId") is > 0 and var ownUseId ? ownUseId : definition.Int("ItemId");
            if (cooldowns.EndOf(characterId, ItemCooldownRegistry.UseKey(useId)) is { } end)
            {
                KeepLatest(definition.Int("SubType"), end);
            }
        }

        return ends;
    }
}
