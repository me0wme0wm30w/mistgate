using Mistgate.Game.GuildWars.StrongPoints;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.GuildWarStrongPoint;

/// <summary>
/// CLIENT_WORLD_REQ_STRONG_POINT_INFO_LIST (60595) -> WORLD_CLIENT_ACK_STRONG_POINT_INFO_LIST_v2. Strong points with
/// persisted owners, status idle.
/// </summary>
[Packet(PacketType.ClientWorldReqStrongPointInfoList)]
public sealed class ReqStrongPointInfoListHandler(GameTables data, StrongPointWarService strongPoints)
    : PacketHandler<CLIENT_WORLD_REQ_STRONG_POINT_INFO_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_REQ_STRONG_POINT_INFO_LIST req)
    {
        var reply = new WORLD_CLIENT_ACK_STRONG_POINT_INFO_LIST_v2();

        foreach (var row in data.Table("GUILD_WAR_STRONG_POINT").Rows)
        {
            reply.StrongPointInfoList.Add(await strongPoints.InfoAsync(row.Int("StrongPointId")));
        }

        await ctx.SendAsync(PacketType.WorldClientAckStrongPointInfoList, reply);
    }
}
