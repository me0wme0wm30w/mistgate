using Mistgate.Game.GuildWars;
using Mistgate.Game.GuildWars.Battlefields;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.GuildWarSabuk;

/// <summary>
/// CLIENT_GAME_REQ_SABUK_WATCHER_TRACE_USER (60651) -> GAME_CLIENT_ACK_SIEGE_WATCHER_TRACE_USER (35147). Sabuk twin of the
/// siege watcher trace: it has no message of its own (no SABUK_WATCHER ack id exists either), so it carries the siege
/// request {start, user_name} and is answered on the siege ack. A commander starts tracing a fighter of its own guild on a
/// running Sabuk field (<see cref="GuildWarWatcherService"/>); the position is then pushed until the trace ends.
/// Stopping a trace always succeeds.
/// </summary>
[Packet(PacketType.ClientGameReqSabukWatcherTraceUser)]
public sealed class ReqSabukWatcherTraceUserHandler(GuildWarWatcherService watcher)
    : PacketHandler<CLIENT_GAME_REQ_SIEGE_WATCHER_TRACE_USER>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_REQ_SIEGE_WATCHER_TRACE_USER req)
    {
        var reply = new GAME_CLIENT_ACK_SIEGE_WATCHER_TRACE_USER { Start = req.Start, UserName = req.UserName };

        if (req.Start)
        {
            var (error, info) = await watcher.TraceAsync(ctx.Session.CharacterId, GuildWarKind.Sabuk, req.UserName);

            reply.Result = GuildService.ErrorResult(error);
            reply.SiegeWatcherTraceUserInfo = info;
        }
        else
        {
            watcher.Stop(ctx.Session.CharacterId);
        }

        await ctx.SendAsync(PacketType.GameClientAckSiegeWatcherTraceUser, reply);
    }
}
