using Mistgate.Game.Guilds;
using Mistgate.Game.UserEvents;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Guild;

/// <summary>
/// CLIENT_GAME_PAINTING_GUILD_TRADE_DATA_LIST (60641) -> GAME_CLIENT_PAINTING_GUILD_TRADE_DATA_LIST. Open trades of the
/// caller's guild for an event.
/// </summary>
[Packet(PacketType.ClientGamePaintingGuildTradeDataList)]
public sealed class PaintingGuildTradeDataListHandler(GuildService guilds, PaintingGuildTradeService trades)
    : PacketHandler<CLIENT_GAME_PAINTING_GUILD_TRADE_DATA_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_PAINTING_GUILD_TRADE_DATA_LIST req)
    {
        var reply = new GAME_CLIENT_PAINTING_GUILD_TRADE_DATA_LIST { UserEventId = req.UserEventId };
        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, _))
        {
            reply.Result = GuildService.ErrorCode(PacketError.GuildNotMember);
        }
        else
        {
            var openTrades = await trades.ListAsync(guild.Id, req.UserEventId);
            reply.PaintingGuildTradeDataList.AddRange(openTrades.Select(PaintingGuildTradeService.View));
        }

        await ctx.SendAsync(PacketType.GameClientPaintingGuildTradeDataList, reply);
    }
}
