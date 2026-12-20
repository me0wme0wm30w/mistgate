using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;
using GuildDevelopRecord = Mistgate.Domain.Guilds.GuildDevelop;
using GuildRecord = Mistgate.Domain.Guilds.Guild;

namespace Mistgate.Server.Handlers.World.GuildDevelop;

/// <summary>
/// CLIENT_WORLD_GUILD_DEVELOP_LEVELUP_COMPLETE (60362) -> GAME_CLIENT_GUILD_DEVELOP_LEVELUP_COMPLETE (to every online
/// member) or WORLD_CLIENT_GUILD_DEVELOP_LEVELUP_FAIL when the success roll fails. Before the timer ends the current
/// level is echoed back.
/// </summary>
[Packet(PacketType.ClientWorldGuildDevelopLevelupComplete)]
public sealed class GuildDevelopLevelupCompleteHandler(GuildService guilds, GuildDevelopService develop)
    : PacketHandler<CLIENT_WORLD_GUILD_DEVELOP_LEVELUP_COMPLETE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_DEVELOP_LEVELUP_COMPLETE req)
    {
        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, _))
        {
            var empty = new GAME_CLIENT_GUILD_DEVELOP_LEVELUP_COMPLETE { Index = req.Index };
            await ctx.SendAsync(PacketType.GameClientGuildDevelopLevelupComplete, empty);
            return;
        }

        var developments = await develop.AllAsync(guild.Id);
        var settled = develop.Settle(developments);
        await guilds.SaveAsync();

        foreach (var (node, success) in settled)
        {
            if (success)
            {
                await AnnounceLevelUpAsync(guild, node);
            }
            else
            {
                var fail = new WORLD_CLIENT_GUILD_DEVELOP_LEVELUP_FAIL
                {
                    Index = (uint)node.DevId,
                    Level = node.Level,
                    Exp = node.Exp,
                };
                await guilds.BroadcastAsync(guild.Id, PacketType.WorldClientGuildDevelopLevelupFail, fail);
            }
        }

        if (settled.Count > 0)
        {
            await guilds.SaveAsync();
            await develop.BroadcastLevelDataAsync(guild, settled.Select(entry => entry.Dev));
        }

        var requestedSettled = settled.Any(entry => entry.Dev.DevId == req.Index);
        if (!requestedSettled)
        {
            var current = developments.FirstOrDefault(development => development.DevId == req.Index);
            var echo = new GAME_CLIENT_GUILD_DEVELOP_LEVELUP_COMPLETE
            {
                Index = req.Index,
                Level = current?.Level ?? 0,
            };
            await ctx.SendAsync(PacketType.GameClientGuildDevelopLevelupComplete, echo);
        }
    }

    private async Task AnnounceLevelUpAsync(GuildRecord guild, GuildDevelopRecord node)
    {
        guilds.History(guild.Id, GuildService.HistoryLevelUp, 0, "", node.Level);

        var complete = new GAME_CLIENT_GUILD_DEVELOP_LEVELUP_COMPLETE { Index = node.DevId, Level = node.Level };
        await guilds.BroadcastAsync(guild.Id, PacketType.GameClientGuildDevelopLevelupComplete, complete);

        var devType = guilds.Data.Table("GUILD_DEV_UI").Find("DevId", node.DevId)?.Int("DevType");
        if (devType == GuildDevelopService.DevTypeSkill && node.Level == 1)
        {
            var unlock = new GAME_CLIENT_NOTIFY_GUILD_DEVELOP_UNLOCK_SKILL { Index = node.DevId };
            await guilds.BroadcastAsync(guild.Id, PacketType.GameClientNotifyGuildDevelopUnlockSkill, unlock);
        }
    }
}
