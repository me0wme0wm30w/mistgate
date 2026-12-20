using Mistgate.Game.Dominions;
using Mistgate.Game.Guilds;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.GuildWarAltar;

/// <summary>
/// CLIENT_WORLD_REQ_ALTAR_INFO_LIST (60733) -> WORLD_CLIENT_ACK_ALTAR_INFO_LIST. Guild altars (GUILD_WAR_ALTAR) with
/// their occupants (taken by killing Altar_MonsterId, GuildWarService); status 1 = occupied.
/// </summary>
[Packet(PacketType.ClientWorldReqAltarInfoList)]
public sealed class ReqAltarInfoListHandler(GameTables data, DominionService dominions)
    : PacketHandler<CLIENT_WORLD_REQ_ALTAR_INFO_LIST>
{
    private const uint StatusFree = 0;
    private const uint StatusOccupied = 1;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_REQ_ALTAR_INFO_LIST req)
    {
        var reply = new WORLD_CLIENT_ACK_ALTAR_INFO_LIST();

        foreach (var row in data.Table("GUILD_WAR_ALTAR").Rows)
        {
            reply.AltarInfoList.Add(await ToAltarInfoAsync(row.Int("StageId")));
        }

        await ctx.SendAsync(PacketType.WorldClientAckAltarInfoList, reply);
    }

    private async Task<_altar_info> ToAltarInfoAsync(int stageId)
    {
        var dominion = await dominions.FindAsync(stageId);
        var owner = dominion is null ? null : await dominions.OwnerAsync(dominion);

        return new _altar_info
        {
            AltarStageTid = stageId,
            AltarStatus = owner is null ? StatusFree : StatusOccupied,
            OccupationGuildInfo = GuildService.Simple(owner),
            OccupyGuildWorldId = (uint)(owner?.WorldId ?? 0),
            OccupyTime = await dominions.OccupyTimeAsync(stageId),
        };
    }
}
