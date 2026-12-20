using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Guilds;
using Mistgate.Game;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Guild;

/// <summary>CLIENT_WORLD_GUILD_WANTED_LIST -> WORLD_CLIENT_GUILD_WANTED_LIST. Active bounties of the guild.</summary>
[Packet(PacketType.ClientWorldGuildWantedList)]
public sealed class GuildWantedListHandler(GuildService guilds, GuildViewService guildViews)
    : PacketHandler<CLIENT_WORLD_GUILD_WANTED_LIST>
{
    private const int DefaultMaxActiveBounties = 2;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_WANTED_LIST req)
    {
        var response = new WORLD_CLIENT_GUILD_WANTED_LIST
        {
            WantedMaxCount = guilds.Info("GuildWantedCount", DefaultMaxActiveBounties),
        };

        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, _))
        {
            response.Result = GuildService.ErrorCode(PacketError.GuildNotMember);
        }
        else
        {
            await AddActiveBountiesAsync(guild.Id, response);
        }

        await ctx.SendAsync(PacketType.WorldClientGuildWantedList, response);
    }

    private async Task AddActiveBountiesAsync(long guildId, WORLD_CLIENT_GUILD_WANTED_LIST response)
    {
        var now = DateTime.UtcNow;
        var bounties = await guilds.Db.Set<GuildWanted>()
            .Where(wanted => wanted.GuildId == guildId && wanted.EndAt >= now)
            .ToListAsync();
        var targets = await guilds.CharactersAsync(bounties.Select(wanted => wanted.TargetCharacterId));

        foreach (var bounty in bounties)
        {
            if (!targets.TryGetValue(bounty.TargetCharacterId, out var target)) continue;

            response.WantedList.Add(new _guild_wanted_list_info
            {
                UserUid = (ulong)target.Id,
                NickName = target.Name,
                ClassId = target.ClassId,
                Level = (uint)target.Level,
                CombatPoint = target.CombatPoint,
                WantedGrade = (uint)bounty.Grade,
                EndTime = (int)UnixTime.Seconds(bounty.EndAt),
                KillCount = bounty.KillCount,
                Locate = guildViews.Locate(target),
                IsLogin = guilds.IsOnline(target.Id),
                KillCountLimit = bounty.KillCountLimit,
            });
        }
    }
}
