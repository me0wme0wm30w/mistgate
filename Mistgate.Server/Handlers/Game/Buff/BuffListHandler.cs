using Mistgate.Game.Buffs;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Buff;

/// <summary>
/// CLIENT_GAME_BUFF_LIST {user_uid} -> GAME_CLIENT_BUFF_LIST {type 1, uid, buff_list}: the active buffs of a player
/// (Game.Buffs.BuffRegistry; own character when user_uid is 0).
/// </summary>
[Packet(PacketType.ClientGameBuffList)]
public sealed class BuffListHandler(BuffRegistry buffs) : PacketHandler<_packet_c_buff_list>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_buff_list req)
    {
        var userUid = req.UserUid != 0 ? req.UserUid : (ulong)(ctx.Session.CharacterId ?? 0);
        var buffList = buffs.ListPacket(BuffRegistry.Player((long)userUid));

        await ctx.SendAsync(PacketType.GameClientBuffList, buffList);
    }
}
