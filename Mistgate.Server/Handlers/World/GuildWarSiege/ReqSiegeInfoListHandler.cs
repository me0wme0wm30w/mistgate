using Mistgate.Game.GuildWars.Siege;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.GuildWarSiege;

/// <summary>
/// CLIENT_WORLD_REQ_SIEGE_INFO_LIST (60601) -> WORLD_CLIENT_ACK_SIEGE_INFO_LIST. Every siege with its persisted owner,
/// its status in the war calendar and this cycle's auction / battle start times.
/// </summary>
[Packet(PacketType.ClientWorldReqSiegeInfoList)]
public sealed class ReqSiegeInfoListHandler(GameTables data, SiegeInfoService siege)
    : PacketHandler<CLIENT_WORLD_REQ_SIEGE_INFO_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_REQ_SIEGE_INFO_LIST req)
    {
        var reply = new WORLD_CLIENT_ACK_SIEGE_INFO_LIST();

        foreach (var row in data.Table("GUILD_WAR_SIEGE").Rows)
        {
            reply.SiegeInfoList.Add(await siege.SiegeInfoAsync(row.Int("SiegeId")));
        }

        await ctx.SendAsync(PacketType.WorldClientAckSiegeInfoList, reply);
    }
}
