using Mistgate.Game.ContentLocks;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Lobby;

/// <summary>
/// CLIENT_LOBBY_CONTENTS_LOCK_LIST -> LOBBY_CLIENT_CONTENTS_LOCK_LIST: the GM content locks in force
/// (ContentLockRegistry).
/// </summary>
[Packet(PacketType.ClientLobbyContentsLockList)]
public sealed class ContentsLockListHandler(ContentLockRegistry locks) : PacketHandler<CLIENT_LOBBY_CONTENTS_LOCK_LIST>
{
    public override Task HandleAsync(PacketContext ctx, CLIENT_LOBBY_CONTENTS_LOCK_LIST req)
    {
        var reply = new LOBBY_CLIENT_CONTENTS_LOCK_LIST();
        reply.LockList.AddRange(locks.Locks);

        return ctx.SendAsync(reply);
    }
}
