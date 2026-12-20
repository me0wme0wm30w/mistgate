using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Guilds;
using Mistgate.Game;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Guild;

/// <summary>
/// CLIENT_GAME_GUILD_DONATION_INFO (60587) -> GAME_CLIENT_GUILD_DONATION_INFO. The caller's donations today, per money
/// type.
/// </summary>
[Packet(PacketType.ClientGameGuildDonationInfo)]
public sealed class GuildDonationInfoHandler(GuildService guilds) : PacketHandler<CLIENT_GAME_GUILD_DONATION_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GUILD_DONATION_INFO req)
    {
        var reply = new GAME_CLIENT_GUILD_DONATION_INFO();
        if (ctx.Session.CharacterId is { } characterId)
        {
            var today = DateTime.UtcNow.Date;
            var todayLogs = await guilds.Db.Set<GuildDonationLog>()
                .Where(log => log.CharacterId == characterId && log.CreatedAt >= today)
                .ToListAsync();

            var perMoneyType = todayLogs
                .GroupBy(log => log.CostType)
                .Select(group => new _character_guild_donation_info
                {
                    MoneyIndex = (uint)group.Key,
                    MoneyAmount = group.Sum(log => log.Amount),
                    DonationTime = UnixTime.Seconds(group.Max(log => log.CreatedAt)),
                });
            reply.CharGuildDonationList.AddRange(perMoneyType);
        }

        await ctx.SendAsync(PacketType.GameClientGuildDonationInfo, reply);
    }
}
