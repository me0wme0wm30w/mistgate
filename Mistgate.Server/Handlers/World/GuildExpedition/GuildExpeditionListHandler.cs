using Mistgate.Game.Guilds;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;
using GuildRecord = Mistgate.Domain.Guilds.Guild;

namespace Mistgate.Server.Handlers.World.GuildExpedition;

/// <summary>
/// CLIENT_WORLD_GUILD_EXPEDITION_LIST (60369) -> WORLD_CLIENT_GUILD_EXPEDITION_LIST. Expeditions of a type with lock
/// state and the guild's daily tickets.
/// </summary>
[Packet(PacketType.ClientWorldGuildExpeditionList)]
public sealed class GuildExpeditionListHandler(GameTables data, GuildService guilds, GuildExpeditionService expeditions)
    : PacketHandler<CLIENT_WORLD_GUILD_EXPEDITION_LIST>
{
    private const int ActiveEventState = 1;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_EXPEDITION_LIST req)
    {
        var reply = new WORLD_CLIENT_GUILD_EXPEDITION_LIST { GuildExpedissionMaxTicket = expeditions.MaxTickets };

        var guild = (await guilds.MineAsync(ctx.Session.CharacterId))?.Guild;
        if (guild is not null)
        {
            expeditions.RefreshTickets(guild);
            await guilds.SaveAsync();
            reply.GuildExpedissionTicket = guild.ExpeditionTickets;
        }

        var shown = data.Table("GUILD_EXPEDITION").Rows
            .Where(row => row.Int("IsShow") > 0)
            .Where(row => req.ExpeditionType == 0 || row.Int("ExpdType") == req.ExpeditionType);

        foreach (var row in shown)
        {
            reply.GuildExpeditionList.Add(await ToEntryAsync(guild, row));
        }

        await ctx.SendAsync(PacketType.WorldClientGuildExpeditionList, reply);
    }

    private async Task<_guild_expedition_list> ToEntryAsync(GuildRecord? guild, CsvRow row)
    {
        var expeditionId = row.Int("ExpdId");
        var active = guild is not null && GuildExpeditionService.Active(guild, expeditionId);

        return new _guild_expedition_list
        {
            GuildExpedissionId = (uint)expeditionId,
            EventState = active ? ActiveEventState : 0,
            IsLock = guild is null || !await expeditions.UnlockedAsync(guild, row),
        };
    }
}
