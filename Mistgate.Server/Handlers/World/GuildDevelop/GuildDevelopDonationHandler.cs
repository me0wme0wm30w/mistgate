using Mistgate.Game.Achievements;
using Mistgate.Game.Guilds;
using Mistgate.Game.Guilds.Coop;
using Mistgate.Game.Items;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;
using GuildDevelopRecord = Mistgate.Domain.Guilds.GuildDevelop;
using GuildRecord = Mistgate.Domain.Guilds.Guild;

namespace Mistgate.Server.Handlers.World.GuildDevelop;

/// <summary>
/// CLIENT_WORLD_GUILD_DEVELOP_DONATION (60363) -> WORLD_CLIENT_GUILD_DEVELOP_DONATION_RESULT +
/// GAME_CLIENT_GUILD_DEVELOP_DONATION_RESULT. Donate DonationMoneyValue of DonationMoneyId to a node: +Reward_DevExp
/// (BonusRate chance of BonusMultiple), +guild exp, +guild funds (Reward_MoneyId2) and the donor's reward
/// (Reward_MoneyId1). A donation counts for the guild cooperative missions on guild technology.
/// </summary>
[Packet(PacketType.ClientWorldGuildDevelopDonation)]
public sealed class GuildDevelopDonationHandler(
    GuildService guilds,
    GuildDevelopService develop,
    InventoryService inventory,
    GuildCoopProgressService coopMissions,
    PlayDataService playData) : PacketHandler<CLIENT_WORLD_GUILD_DEVELOP_DONATION>
{
    /// <summary>Rates and multipliers in the table are per ten thousand.</summary>
    private const int RateBase = 10000;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_DEVELOP_DONATION req)
    {
        var reply = new WORLD_CLIENT_GUILD_DEVELOP_DONATION_RESULT { Index = req.Index };
        var game = new GAME_CLIENT_GUILD_DEVELOP_DONATION_RESULT();

        reply.Result = await Donate(ctx, req.Index, reply, game);

        await ctx.SendAsync(PacketType.WorldClientGuildDevelopDonationResult, reply);
        if (reply.Result == 0)
        {
            await ctx.SendAsync(PacketType.GameClientGuildDevelopDonationResult, game);
            await coopMissions.OnContentUsedAsync(ctx.Session.CharacterId ?? 0, CoopContents.Technology);
            await playData.RecordAsync(ctx, ctx.Session.CharacterId ?? 0, PlayDataEvents.GuildDonated());
        }
    }

    private async Task<int> Donate(
        PacketContext ctx,
        int index,
        WORLD_CLIENT_GUILD_DEVELOP_DONATION_RESULT reply,
        GAME_CLIENT_GUILD_DEVELOP_DONATION_RESULT game)
    {
        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var member))
        {
            return GuildService.ErrorCode(PacketError.GuildNotMember);
        }

        var developments = await develop.AllAsync(guild.Id);
        var node = developments.FirstOrDefault(development => development.DevId == index)
            ?? await develop.GetAsync(guild.Id, index);

        var row = develop.LevelRow(index, node.Level);
        if (CheckDonatable(guild, node, row, developments) is { } error)
        {
            return GuildService.ErrorCode(error);
        }

        var donation = -row!.Long("DonationMoneyValue");
        if (await inventory.AddCurrencyAsync(member.CharacterId, row.Int("DonationMoneyId"), donation) is not { } used)
        {
            return GuildService.ErrorCode(PacketError.GuildNotEnoughCost);
        }

        game.UserUseCostInfo = used;

        var exp = row.Int("Reward_DevExp");
        reply.IsHappyBonus = Random.Shared.Next(RateBase) < row.Int("BonusRate");
        if (reply.IsHappyBonus)
        {
            exp = exp * Math.Max(RateBase, row.Int("BonusMultiple")) / RateBase * 2;
        }

        node.Exp = Math.Min(row.Int("LevelUpExp"), node.Exp + exp);
        node.SkillPoint += row.Int("Reward_SkillPoint");

        await GrantDonorRewardAsync(member.CharacterId, row, reply, game);

        var guildReward = row.Int("Reward_MoneyId2");
        if (guildReward > 0)
        {
            await guilds.AddCurrencyAsync(guild.Id, guildReward, row.Long("Reward_MoneyIdValue2"));
        }

        await guilds.AddExpAsync(guild, row.Long("Reward_GuildExp"));
        await guilds.SaveAsync();

        reply.RewardDevelopExp = exp;
        reply.ResultDevelopExp = node.Exp;
        reply.SkillPoint = node.SkillPoint;
        game.SkillPoint = node.SkillPoint;
        await develop.BroadcastLevelDataAsync(guild, [node]);

        return 0;
    }

    private PacketError? CheckDonatable(
        GuildRecord guild,
        GuildDevelopRecord node,
        CsvRow? row,
        List<GuildDevelopRecord> developments)
    {
        if (row is null) return PacketError.GuildWrongData;
        if (!develop.IsUnlocked(guild, node.DevId, node.Level, developments)) return PacketError.GuildDevelopLock;
        if (node.LevelupEndAt > 0) return PacketError.GuildDevelopLevelupTime;
        if (develop.IsMaxLevel(node.DevId, node.Level)) return PacketError.GuildDevelopMaxLevel;
        if (node.Exp >= row.Int("LevelUpExp")) return PacketError.GuildDevelopExpMax;

        return null;
    }

    private async Task GrantDonorRewardAsync(
        long characterId,
        CsvRow row,
        WORLD_CLIENT_GUILD_DEVELOP_DONATION_RESULT reply,
        GAME_CLIENT_GUILD_DEVELOP_DONATION_RESULT game)
    {
        var userReward = row.Int("Reward_MoneyId1");
        if (userReward <= 0) return;

        var reward = await inventory.AddCurrencyAsync(characterId, userReward, row.Long("Reward_MoneyIdValue1"));
        if (reward is null) return;

        reply.UserRewardCostInfoList.Add(reward);
        game.UserRewardCostInfoList.Add(reward);
    }
}
