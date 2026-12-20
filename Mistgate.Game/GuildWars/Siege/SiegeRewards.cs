using Mistgate.Game.Guilds;
using Mistgate.GameData;

namespace Mistgate.Game.GuildWars.Siege;

/// <summary>
/// Siege reward mail: the winning guild's members get the guild reward mail; every fighter gets a personal reward by camp
/// and siege points, and the MVP one more.
/// </summary>
internal sealed class SiegeRewards(GuildWarResultService results, GuildService guilds)
{
    private const int WinnerRewardType = 1;
    private const int LoserRewardType = 2;
    private const int MvpRewardType = 3;

    public async Task MailGuildRewardAsync(long winner, int mailPresetId)
    {
        if (winner <= 0 || mailPresetId <= 0)
        {
            return;
        }

        foreach (var member in await guilds.MembersAsync(winner))
        {
            await results.Mail.SendPresetAsync(member.CharacterId, mailPresetId);
        }
    }

    public async Task MailPersonalRewardsAsync(GuildWarBattle battle, long winner)
    {
        foreach (var user in battle.Users.Values)
        {
            var rewardType = user.GuildId == winner ? WinnerRewardType : LoserRewardType;
            if (RewardRow(rewardType, user.Total) is { } reward)
            {
                await results.MailRewardRowAsync(user.CharacterId, reward);
            }
        }

        if (battle.Mvp() is { } mvp && RewardRow(MvpRewardType, 0) is { } mvpReward)
        {
            await results.MailRewardRowAsync(mvp.CharacterId, mvpReward);
        }
    }

    private CsvRow? RewardRow(int type, uint points)
    {
        var rows = guilds.Data.Table("GUILD_WAR_SIEGE_REWARD").Rows
            .Where(row => row.Int("RewardType") == type)
            .ToList();

        var inRange = rows.FirstOrDefault(row => IsInPointRange(row, points));

        return inRange ?? rows.LastOrDefault(row => points >= row.Long("SiegePointMin"));
    }

    private static bool IsInPointRange(CsvRow row, uint points)
    {
        var min = row.Long("SiegePointMin");
        var max = row.Long("SiegePointMax");

        return points >= min && (points <= max || max == 0 && points == 0);
    }
}
