using Mistgate.Game.ContentLocks;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Notify;

/// <summary>
/// CLIENT_GAME_CONTENTS_LOCK_LIST -> GAME_CLIENT_CONTENTS_LOCK_LIST: the GM content locks in force
/// (ContentLockRegistry).
/// </summary>
[Packet(PacketType.ClientGameContentsLockList)]
public sealed class ContentsLockListHandler(ContentLockRegistry locks) : PacketHandler<CLIENT_GAME_CONTENTS_LOCK_LIST>
{
    public override Task HandleAsync(PacketContext ctx, CLIENT_GAME_CONTENTS_LOCK_LIST req)
    {
        var reply = new GAME_CLIENT_CONTENTS_LOCK_LIST();
        reply.LockList.AddRange(locks.Locks);

        return ctx.SendAsync(PacketType.GameClientContentsLockList, reply);
    }
}
