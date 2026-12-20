using Mistgate.Game;
using Mistgate.Game.Guilds;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;
using GuildDevelopRecord = Mistgate.Domain.Guilds.GuildDevelop;
using GuildRecord = Mistgate.Domain.Guilds.Guild;

namespace Mistgate.Server.Handlers.World.GuildDevelop;

/// <summary>
/// CLIENT_WORLD_GUILD_DEVELOP_LEVELUP_START (60361) -> WORLD_CLIENT_GUILD_DEVELOP_LEVELUP_START. A node with full exp
/// starts its timed level-up (LevelUpTime minutes), paying LevelUpMoneyId1..4 from guild funds.
/// </summary>
[Packet(PacketType.ClientWorldGuildDevelopLevelupStart)]
public sealed class GuildDevelopLevelupStartHandler(GuildService guilds, GuildDevelopService develop)
    : PacketHandler<CLIENT_WORLD_GUILD_DEVELOP_LEVELUP_START>
{
    private const int SecondsPerMinute = 60;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_DEVELOP_LEVELUP_START req)
    {
        var reply = new WORLD_CLIENT_GUILD_DEVELOP_LEVELUP_START { Index = req.Index };

        reply.Result = await Start(ctx, req.Index, reply);

        await ctx.SendAsync(PacketType.WorldClientGuildDevelopLevelupStart, reply);
    }

    private async Task<int> Start(PacketContext ctx, int index, WORLD_CLIENT_GUILD_DEVELOP_LEVELUP_START reply)
    {
        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var member))
        {
            return GuildService.ErrorCode(PacketError.GuildNotMember);
        }

        if (!guilds.Can(member, "Can_Inventory")) return GuildService.ErrorCode(PacketError.GuildNotAuthority);

        var developments = await develop.AllAsync(guild.Id);
        var node = developments.FirstOrDefault(development => development.DevId == index)
            ?? await develop.GetAsync(guild.Id, index);
        reply.DevelopLevel = node.Level;

        var row = develop.LevelRow(index, node.Level);
        if (CheckStartable(guild, node, row, developments) is { } error)
        {
            return GuildService.ErrorCode(error);
        }

        var costs = GuildDevelopService.Costs(row!, "LevelUpMoneyId", "LevelUpMoneyValue").ToList();
        if (!await CanAffordAsync(guild, costs))
        {
            return GuildService.ErrorCode(PacketError.GuildNotEnoughCost);
        }

        foreach (var (type, value) in costs)
        {
            await guilds.AddCurrencyAsync(guild.Id, type, -value);
        }

        var seconds = Math.Max(1, row!.Int("LevelUpTime")) * SecondsPerMinute;
        node.LevelupEndAt = UnixTime.Now + seconds;
        node.LevelupMaxTime = seconds;
        await guilds.SaveAsync();

        reply.RemainTime = seconds;
        reply.MaxTime = seconds;
        await develop.BroadcastLevelDataAsync(guild, [node]);

        return 0;
    }

    private PacketError? CheckStartable(
        GuildRecord guild,
        GuildDevelopRecord node,
        CsvRow? row,
        List<GuildDevelopRecord> developments)
    {
        if (row is null) return PacketError.GuildWrongData;
        if (node.LevelupEndAt > 0) return PacketError.GuildDevelopLevelupTime;
        if (develop.IsMaxLevel(node.DevId, node.Level)) return PacketError.GuildDevelopMaxLevel;
        if (!develop.IsUnlocked(guild, node.DevId, node.Level + 1, developments)) return PacketError.GuildDevelopLock;
        if (node.Exp < row.Int("LevelUpExp")) return PacketError.GuildDevelopNotEnoughExp;

        return null;
    }

    private async Task<bool> CanAffordAsync(GuildRecord guild, IEnumerable<(int Type, long Value)> costs)
    {
        foreach (var (type, value) in costs)
        {
            var balance = await guilds.CurrencyAsync(guild.Id, type);
            if (balance.Amount < value)
            {
                return false;
            }
        }

        return true;
    }
}
