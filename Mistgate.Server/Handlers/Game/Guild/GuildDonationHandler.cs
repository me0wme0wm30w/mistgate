using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Guilds;
using Mistgate.Game.Achievements;
using Mistgate.Game.Guilds;
using Mistgate.Game.Guilds.Coop;
using Mistgate.Game.Items;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Guild;

/// <summary>
/// CLIENT_GAME_GUILD_DONATION (60584) -> GAME_CLIENT_GUILD_DONATION. Daily donation (GUILD_DONATION by DonationId =
/// cost type / item id): pays DonationValue, gives the guild exp + funds and the member the RewardType01 cost,
/// DonationCount times per day. A donation counts for the guild cooperative missions on guild support.
/// </summary>
[Packet(PacketType.ClientGameGuildDonation)]
public sealed class GuildDonationHandler(
    GuildService guilds,
    InventoryService inventory,
    GuildCoopProgressService coopMissions,
    PlayDataService playData)
    : PacketHandler<CLIENT_GAME_GUILD_DONATION>
{
    private const int DonationTypeItem = 2;
    private const int GuildFundCostType = 92;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GUILD_DONATION req)
    {
        var reply = new GAME_CLIENT_GUILD_DONATION();
        var donatedItems = new ItemChanges();
        reply.Result = await Donate(ctx, req, reply, donatedItems);

        await ctx.SendAsync(PacketType.GameClientGuildDonation, reply);

        if (reply.Result == 0 && ctx.Session.CharacterId is { } characterId)
        {
            // the reply has no item field: the donated stacks follow on their own
            await ItemOpsService.PushAsync(ctx, donatedItems);
            await coopMissions.OnContentUsedAsync(characterId, CoopContents.Support);
            await playData.RecordAsync(ctx, characterId, PlayDataEvents.GuildSupported());
        }
    }

    private async Task<int> Donate(
        PacketContext ctx,
        CLIENT_GAME_GUILD_DONATION req,
        GAME_CLIENT_GUILD_DONATION reply,
        ItemChanges donatedItems)
    {
        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var member))
        {
            return GuildService.ErrorCode(PacketError.GuildNotMember);
        }

        var row = guilds.Data.Table("GUILD_DONATION").Find("DonationId", req.CostType);
        if (row is null)
        {
            return GuildService.ErrorCode(PacketError.GuildDonationInvalidIndex);
        }

        var today = DateTime.UtcNow.Date;
        var logs = guilds.Db.Set<GuildDonationLog>();
        var donationsToday = await logs.CountAsync(log =>
            log.CharacterId == member.CharacterId && log.CostType == req.CostType && log.CreatedAt >= today);
        if (donationsToday >= Math.Max(1, row.Int("DonationCount")))
        {
            return GuildService.ErrorCode(PacketError.GuildDonationCountMax);
        }

        var value = Math.Max(1, row.Long("DonationValue"));
        if (row.Int("DonationType") == DonationTypeItem)
        {
            if (!await TryConsumeItemsAsync(member.CharacterId, req.CostType, value, donatedItems))
            {
                return GuildService.ErrorCode(PacketError.GuildDonationNotEnoughMeterial);
            }
        }
        else if (await inventory.AddCurrencyAsync(member.CharacterId, req.CostType, -value) is { } used)
        {
            reply.UseCost = used;
        }
        else
        {
            return GuildService.ErrorCode(PacketError.GuildDonationNotEnoughCost);
        }

        await GrantMemberRewardAsync(member.CharacterId, row, reply);
        await guilds.AddCurrencyAsync(guild.Id, GuildFundCostType, row.Long("RewardGuildContribution"));
        logs.Add(new GuildDonationLog
        {
            GuildId = guild.Id,
            CharacterId = member.CharacterId,
            CostType = req.CostType,
            Amount = value,
        });
        guilds.History(guild.Id, GuildService.HistoryDonation, member.CharacterId, "", value, req.CostType, value);
        await guilds.AddExpAsync(guild, row.Long("RewardGuildPoint"));
        await guilds.SaveAsync();

        return 0;
    }

    private async Task GrantMemberRewardAsync(long characterId, CsvRow row, GAME_CLIENT_GUILD_DONATION reply)
    {
        var rewardType = row.Int("RewardId01");
        var rewardValue = row.Long("RewardValue01");
        if (rewardType > 0 && rewardValue > 0)
        {
            await inventory.AddCurrencyAsync(characterId, rewardType, rewardValue);
            reply.UserRewardCost = new _reward_cost_info { CostType = rewardType, Value = rewardValue };
        }
    }

    /// <summary>
    /// Consumes <paramref name="value"/> units of the item across unlocked, unequipped stacks; false when not enough are
    /// owned. The stacks it took from go to <paramref name="donatedItems"/>.
    /// </summary>
    private async Task<bool> TryConsumeItemsAsync(long characterId, int itemIndex, long value, ItemChanges donatedItems)
    {
        var items = await inventory.ListAsync(characterId);
        var stacks = items.Where(item => item.ItemIndex == itemIndex && !item.IsEquipped && !item.IsLocked).ToList();
        if (value > int.MaxValue || stacks.Sum(item => (long)item.StackCount) < value)
        {
            return false;
        }

        var left = (int)value;
        foreach (var stack in stacks)
        {
            var take = Math.Min(left, stack.StackCount);
            if (!inventory.Consume(stack, take))
            {
                return false;
            }

            donatedItems.AddStack(stack);

            left -= take;
            if (left == 0)
            {
                break;
            }
        }

        return left == 0;
    }
}
