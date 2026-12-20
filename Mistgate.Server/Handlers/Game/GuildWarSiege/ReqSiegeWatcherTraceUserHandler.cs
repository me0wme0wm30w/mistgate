using Mistgate.Game.GuildWars;
using Mistgate.Game.GuildWars.Battlefields;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.GuildWarSiege;

/// <summary>
/// CLIENT_GAME_REQ_SIEGE_WATCHER_TRACE_USER (60608) -> GAME_CLIENT_ACK_SIEGE_WATCHER_TRACE_USER. A commander starts tracing a
/// fighter of its own camp in a running siege (<see cref="GuildWarWatcherService"/>); the position is then pushed until
/// the trace ends. Stopping a trace always succeeds.
/// </summary>
[Packet(PacketType.ClientGameReqSiegeWatcherTraceUser)]
public sealed class ReqSiegeWatcherTraceUserHandler(GuildWarWatcherService watcher)
    : PacketHandler<CLIENT_GAME_REQ_SIEGE_WATCHER_TRACE_USER>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_REQ_SIEGE_WATCHER_TRACE_USER req)
    {
        var reply = new GAME_CLIENT_ACK_SIEGE_WATCHER_TRACE_USER { Start = req.Start, UserName = req.UserName };

        if (req.Start)
        {
            var (error, info) = await watcher.TraceAsync(ctx.Session.CharacterId, GuildWarKind.Siege, req.UserName);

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
