using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Guilds;
using Mistgate.Domain.Items;
using Mistgate.Game.Items;
using Mistgate.Game.Rolls;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.Guilds;

/// <summary>
/// Guild gift boxes (GUILD_GIFT / GUILD_GIFT_LEVEL). Opening a box rolls one reward by GiftRatio (type 1 = cost, sub = cost
/// type; type 4 = item, sub = item id), grows the guild gift exp/level and fills the golden key box.
/// </summary>
public sealed class GuildGiftService(GuildService guilds, InventoryService inventory)
{
    public const int GainTypeCost = 1;

    public const int GainTypeItem = 4;

    private const int MaxRewardSlots = 20;

    /// <summary>How long an unopened gift is kept when GUILD_INFO has no GuildGift_Maintain_Time.</summary>
    private const int DefaultKeepSeconds = 86400;

    private DbSet<GuildGift> Set => guilds.Db.Set<GuildGift>();

    public CsvRow? Def(int giftId) => guilds.Data.Table("GUILD_GIFT").Find("GiftId", giftId);

    public CsvRow? LevelRow(int level) => guilds.Data.Table("GUILD_GIFT_LEVEL").Find("GiftLevel", level);

    /// <summary>Put a gift box into a member's gift list. Call SaveAsync, then <see cref="NotifyAsync"/>, after.</summary>
    public GuildGift Give(Guild guild, long characterId, int giftId, long senderId, string senderName)
    {
        var definition = Def(giftId);
        var keepSeconds = guilds.Info("GuildGift_Maintain_Time", DefaultKeepSeconds);

        var gift = new GuildGift
        {
            GuildId = guild.Id,
            CharacterId = characterId,
            GiftId = giftId,
            TabType = definition?.Int("GiftTabNo") ?? 0,
            SenderId = senderId,
            SenderName = senderName,
            EndAt = DateTime.UtcNow.AddSeconds(keepSeconds),
        };

        Set.Add(gift);

        return gift;
    }

    /// <summary>
    /// Show saved new gifts to their receivers (GAME_CLIENT_REWARD_GUILD_GIFT): the gift list of a member online gains
    /// them without being reopened.
    /// </summary>
    public async Task NotifyAsync(IEnumerable<GuildGift> given)
    {
        foreach (var gift in given)
        {
            var reward = new GAME_CLIENT_REWARD_GUILD_GIFT { GuildGiftInfo = View(gift) };
            await guilds.SendAsync(gift.CharacterId, PacketType.GameClientRewardGuildGift, reward);
        }
    }

    public async Task<List<GuildGift>> ListAsync(long characterId, int tabType)
    {
        var now = DateTime.UtcNow;
        var gifts = await Set.Where(gift => gift.CharacterId == characterId).ToListAsync();

        var expired = gifts.Where(gift => !gift.IsOpen && gift.EndAt < now).ToList();
        Set.RemoveRange(expired);

        return gifts
            .Except(expired)
            .Where(gift => tabType == 0 || gift.TabType == tabType)
            .OrderByDescending(gift => gift.ReceivedAt)
            .ToList();
    }

    public Task<GuildGift?> FindAsync(long characterId, long giftUid)
    {
        return Set.FirstOrDefaultAsync(gift => gift.Id == giftUid && gift.CharacterId == characterId);
    }

    public void Delete(IEnumerable<GuildGift> gifts) => Set.RemoveRange(gifts);

    public static _guild_gift_info View(GuildGift x)
    {
        return new _guild_gift_info
        {
            GiftUid = (ulong)x.Id,
            GiftId = (uint)x.GiftId,
            GiftTapType = (uint)x.TabType,
            SendCharacterUid = (ulong)x.SenderId,
            SendCharacterName = x.SenderName,
            IsOpen = x.IsOpen ? 1u : 0u,
            GainGiftType = (uint)x.GainType,
            GainGiftSubType = (uint)x.GainSubType,
            GainGiftValue = (uint)x.GainValue,
            GiftRecvDate = (ulong)UnixTime.Seconds(x.ReceivedAt),
            GiftEndDate = (ulong)UnixTime.Seconds(x.EndAt),
        };
    }

    /// <summary>Roll one reward of a GUILD_GIFT row by GiftRatio.</summary>
    public (int Type, int Sub, int Value) Roll(int giftId)
    {
        var definition = Def(giftId);
        if (definition is null)
        {
            return (0, 0, 0);
        }

        var rewards = Enumerable.Range(1, MaxRewardSlots)
            .Select(slot => (
                Type: definition.Int($"GiftType{slot}"),
                Sub: definition.Int($"GiftTypeSub{slot}"),
                Value: definition.Int($"GiftValue{slot}"),
                Ratio: definition.Int($"GiftRatio{slot}")))
            .Where(reward => reward.Type > 0 && reward.Ratio > 0)
            .ToList();

        if (rewards.Count == 0)
        {
            return (0, 0, 0);
        }

        var picked = rewards[WeightedRoll.Index(rewards, reward => reward.Ratio, ZeroWeightFallback.First)];

        return (picked.Type, picked.Sub, picked.Value);
    }

    /// <summary>
    /// Grant a rolled reward to a character; collects the changed items / costs into the given lists.
    /// </summary>
    public async Task GrantAsync(
        long characterId,
        int type,
        int subType,
        int value,
        List<InventoryItem> items,
        List<_cost_info> costs)
    {
        if (subType <= 0)
        {
            return;
        }

        if (type == GainTypeCost)
        {
            var balance = await inventory.AddCurrencyAsync(characterId, subType, value);
            if (balance is not null)
            {
                costs.RemoveAll(cost => cost.CostSubType == balance.CostSubType);
                costs.Add(balance);
            }

            return;
        }

        if (type == GainTypeItem)
        {
            var item = await inventory.AddItemAsync(characterId, subType, Math.Max(1, value));
            if (!items.Contains(item))
            {
                items.Add(item);
            }
        }
    }

    /// <summary>Open a gift: roll + grant, add the guild gift exp / golden key. Call SaveAsync after.</summary>
    public async Task OpenAsync(Guild guild, GuildGift gift, List<InventoryItem> items, List<_cost_info> costs)
    {
        var (type, subType, value) = Roll(gift.GiftId);

        gift.IsOpen = true;
        gift.GainType = type;
        gift.GainSubType = subType;
        gift.GainValue = value;

        await GrantAsync(gift.CharacterId, type, subType, value, items, costs);

        var definition = Def(gift.GiftId);
        guild.GiftExp += definition?.Int("GiftExp") ?? 0;
        guild.GiftBoxKey += definition?.Int("GiftGoldenKey") ?? 0;

        LevelUpGifts(guild);
    }

    /// <summary>Spends gift exp on levels while the next level exists.</summary>
    private void LevelUpGifts(Guild guild)
    {
        while (LevelRow(guild.GiftLevel) is { } level && LevelRow(guild.GiftLevel + 1) is not null)
        {
            var expToNext = level.Int("ReqExptoNextLevel");
            if (expToNext <= 0 || guild.GiftExp < expToNext)
            {
                return;
            }

            guild.GiftExp -= expToNext;
            guild.GiftLevel++;
        }
    }
}
