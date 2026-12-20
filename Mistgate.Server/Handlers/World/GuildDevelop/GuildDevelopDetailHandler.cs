using Mistgate.Game;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.GuildDevelop;

/// <summary>
/// CLIENT_WORLD_GUILD_DEVELOP_DETAIL (60360) -> WORLD_CLIENT_GUILD_DEVELOP_DETAIL. One development node: level, exp,
/// level-up / skill timers, guild funds.
/// </summary>
[Packet(PacketType.ClientWorldGuildDevelopDetail)]
public sealed class GuildDevelopDetailHandler(GuildService guilds, GuildDevelopService develop)
    : PacketHandler<CLIENT_WORLD_GUILD_DEVELOP_DETAIL>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_DEVELOP_DETAIL req)
    {
        var reply = new WORLD_CLIENT_GUILD_DEVELOP_DETAIL { Index = req.Index };

        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, _))
        {
            reply.Result = GuildService.ErrorCode(PacketError.GuildNotMember);
        }
        else if (!develop.Exists(req.Index))
        {
            reply.Result = GuildService.ErrorCode(PacketError.GuildWrongData);
        }
        else
        {
            var developments = await develop.AllAsync(guild.Id);
            var settled = develop.Settle(developments);
            if (settled.Count > 0)
            {
                await guilds.SaveAsync();
            }

            var node = developments.FirstOrDefault(development => development.DevId == req.Index);
            var now = UnixTime.Now;
            var levelingUp = node is { LevelupEndAt: > 0 };

            reply.Level = node?.Level ?? 0;
            reply.Exp = node?.Exp ?? 0;
            reply.IsLevelUpStart = levelingUp;
            reply.LevelupRemainTime = levelingUp ? (int)Math.Max(0, node!.LevelupEndAt - now) : 0;
            reply.LevelupMaxTime = node?.LevelupMaxTime ?? 0;
            reply.GuildCostInfo.AddRange(await guilds.CurrenciesAsync(guild.Id));
            reply.IsSkillStart = node is { SkillEndAt: > 0 } && node.SkillEndAt > now;
            reply.SkillRemainTime = reply.IsSkillStart ? node!.SkillEndAt - now : 0;
            reply.SkillPoint = node?.SkillPoint ?? 0;

            if (settled.Count > 0)
            {
                await develop.BroadcastLevelDataAsync(guild, settled.Select(entry => entry.Dev));
            }
        }

        await ctx.SendAsync(PacketType.WorldClientGuildDevelopDetail, reply);
    }
}
