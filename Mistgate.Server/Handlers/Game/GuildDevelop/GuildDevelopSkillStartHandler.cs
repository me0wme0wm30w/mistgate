using Mistgate.Game;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.GuildDevelop;

/// <summary>
/// CLIENT_GAME_GUILD_DEVELOP_SKILL_START (60568) -> GAME_CLIENT_GUILD_DEVELOP_SKILL_START. Activate a learned guild skill
/// node (level >= 1) for ActivateTimeMinute (default 60), paying its LevelUpMoney costs from guild funds; members are
/// notified.
/// </summary>
[Packet(PacketType.ClientGameGuildDevelopSkillStart)]
public sealed class GuildDevelopSkillStartHandler(GuildService guilds, GuildDevelopService develop)
    : PacketHandler<CLIENT_GAME_GUILD_DEVELOP_SKILL_START>
{
    private const int DefaultActivateMinutes = 60;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GUILD_DEVELOP_SKILL_START req)
    {
        var reply = new GAME_CLIENT_GUILD_DEVELOP_SKILL_START { Index = req.Index };
        reply.Result = await Start(ctx, req.Index, reply);

        await ctx.SendAsync(PacketType.GameClientGuildDevelopSkillStart, reply);
    }

    private async Task<int> Start(PacketContext ctx, int index, GAME_CLIENT_GUILD_DEVELOP_SKILL_START reply)
    {
        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var member))
        {
            return GuildService.ErrorCode(PacketError.GuildNotMember);
        }

        if (member.Grade > GuildService.GradeVice && !guilds.Can(member, "Can_War"))
        {
            return GuildService.ErrorCode(PacketError.GuildNotAuthority);
        }

        var node = await develop.FindAsync(guild.Id, index);
        if (node is null || node.Level < 1)
        {
            return GuildService.ErrorCode(PacketError.GuildDevelopNotSkillStart);
        }

        var now = UnixTime.Now;
        if (node.SkillEndAt > now)
        {
            return GuildService.ErrorCode(PacketError.GuildDevelopSkillStart);
        }

        var row = develop.LevelRow(index, node.Level) ?? develop.LevelRow(index, node.Level - 1);
        if (row is not null)
        {
            var costs = GuildDevelopService.Costs(row, "LevelUpMoneyId", "LevelUpMoneyValue").ToList();
            foreach (var (type, value) in costs)
            {
                if ((await guilds.CurrencyAsync(guild.Id, type)).Amount < value)
                {
                    return GuildService.ErrorCode(PacketError.GuildNotEnoughCost);
                }
            }

            foreach (var (type, value) in costs)
            {
                await guilds.AddCurrencyAsync(guild.Id, type, -value);
            }
        }

        var minutes = row?.Int("ActivateTimeMinute") is > 0 and var activateMinutes
            ? activateMinutes
            : DefaultActivateMinutes;
        node.SkillEndAt = now + minutes * 60L;
        await guilds.SaveAsync();

        reply.SkillRemainingTime = node.SkillEndAt - now;
        await guilds.BroadcastAsync(
            guild.Id,
            PacketType.GameClientNotifyGuildDevelopSkillStart,
            new GAME_CLIENT_NOTIFY_GUILD_DEVELOP_SKILL_START { Index = index });

        return 0;
    }
}
