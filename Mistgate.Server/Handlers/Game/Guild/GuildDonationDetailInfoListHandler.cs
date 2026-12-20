using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Guilds;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Guild;

/// <summary>
/// CLIENT_GAME_GUILD_DONATION_DETAIL_INFO_LIST (60588) -> GAME_CLIENT_GUILD_DONATION_DETAIL_INFO_LIST. Daily / weekly
/// donations per member.
/// </summary>
[Packet(PacketType.ClientGameGuildDonationDetailInfoList)]
public sealed class GuildDonationDetailInfoListHandler(GuildService guilds)
    : PacketHandler<CLIENT_GAME_GUILD_DONATION_DETAIL_INFO_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GUILD_DONATION_DETAIL_INFO_LIST req)
    {
        var reply = new GAME_CLIENT_GUILD_DONATION_DETAIL_INFO_LIST();
        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, _))
        {
            reply.Result = GuildService.ErrorCode(PacketError.GuildNotMember);
        }
        else
        {
            var today = DateTime.UtcNow.Date;
            var daysSinceMonday = ((int)today.DayOfWeek + 6) % 7;
            var weekStart = today.AddDays(-daysSinceMonday);

            var weekLogs = await guilds.Db.Set<GuildDonationLog>()
                .Where(log => log.GuildId == guild.Id && log.CreatedAt >= weekStart)
                .ToListAsync();

            foreach (var member in await guilds.MembersAsync(guild.Id))
            {
                var memberLogs = weekLogs.Where(log => log.CharacterId == member.CharacterId).ToList();

                var detail = new member_donation_detail_info { UserUid = (ulong)member.CharacterId };
                detail.DailyDonationCost.AddRange(Totals(memberLogs.Where(log => log.CreatedAt >= today)));
                detail.WeeklyDonationCost.AddRange(Totals(memberLogs));
                reply.DetailList.Add(detail);
            }
        }

        await ctx.SendAsync(PacketType.GameClientGuildDonationDetailInfoList, reply);
    }

    private static IEnumerable<_cost_info> Totals(IEnumerable<GuildDonationLog> logs) =>
        logs.GroupBy(log => log.CostType)
            .Select(group => new _cost_info { CostSubType = group.Key, CurrentValue = group.Sum(log => log.Amount) });
}
