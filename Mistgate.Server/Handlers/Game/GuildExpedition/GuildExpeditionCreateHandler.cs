using Mistgate.Game;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.GuildExpedition;

/// <summary>
/// CLIENT_GAME_GUILD_EXPEDITION_CREATE (60371) -> GAME_CLIENT_GUILD_EXPEDITION_CREATE. Master / vice opens an expedition:
/// one daily ticket + GenCost (guild funds), open for ExpireTime seconds. Members see it as active in the expedition list.
/// </summary>
[Packet(PacketType.ClientGameGuildExpeditionCreate)]
public sealed class GuildExpeditionCreateHandler(GuildService guilds, GuildExpeditionService expeditions)
    : PacketHandler<CLIENT_GAME_GUILD_EXPEDITION_CREATE>
{
    private const int CostTypeCost = 1;
    private const int MinimumOpenSeconds = 60;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GUILD_EXPEDITION_CREATE req)
    {
        var reply = new GAME_CLIENT_GUILD_EXPEDITION_CREATE { GuildExpedissionId = req.GuildExpedissionId };
        reply.Result = await Create(ctx, (int)req.GuildExpedissionId);

        await ctx.SendAsync(PacketType.GameClientGuildExpeditionCreate, reply);
    }

    private async Task<int> Create(PacketContext ctx, int expeditionId)
    {
        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var member))
        {
            return GuildService.ErrorCode(PacketError.ServerExpeditionNotGuildMember);
        }

        if (member.Grade > GuildService.GradeVice)
        {
            return GuildService.ErrorCode(PacketError.GuildNotAuthority);
        }

        if (expeditions.Expedition(expeditionId) is not { } row)
        {
            return GuildService.ErrorCode(PacketError.GuildWrongData);
        }

        if (!await expeditions.UnlockedAsync(guild, row))
        {
            return GuildService.ErrorCode(PacketError.GuildDevelopLock);
        }

        if (guild.ActiveExpeditionEndAt > UnixTime.Now)
        {
            return GuildService.ErrorCode(PacketError.GuildReservedPacket);
        }

        expeditions.RefreshTickets(guild);
        if (guild.ExpeditionTickets <= 0)
        {
            return GuildService.ErrorCode(PacketError.GuildNotEnoughCost);
        }

        var costType = row.Int("GenCostTypeSub");
        if (row.Int("GenCostType") == CostTypeCost
            && costType > 0
            && await guilds.AddCurrencyAsync(guild.Id, costType, -row.Long("GenCostValue")) is null)
        {
            return GuildService.ErrorCode(PacketError.GuildNotEnoughCost);
        }

        guild.ExpeditionTickets--;
        guild.ActiveExpeditionId = expeditionId;
        guild.ActiveExpeditionEndAt = UnixTime.Now + Math.Max(MinimumOpenSeconds, row.Int("ExpireTime"));
        await guilds.SaveAsync();

        return 0;
    }
}
