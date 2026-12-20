using Mistgate.Game.Dominions;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Dominion;

/// <summary>
/// CLIENT_WORLD_DOMINION_CAPTURE_MAP_REGION_INFO_LIST -> WORLD_CLIENT_DOMINION_CAPTURE_MAP_REGION_INFO_LIST. Owners of
/// the dominions of one region (region = dominion id).
/// </summary>
[Packet(PacketType.ClientWorldDominionCaptureMapRegionInfoList)]
public sealed class DominionCaptureMapRegionInfoListHandler(DominionService dominions)
    : PacketHandler<CLIENT_WORLD_DOMINION_CAPTURE_MAP_REGION_INFO_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_DOMINION_CAPTURE_MAP_REGION_INFO_LIST req)
    {
        var response = new WORLD_CLIENT_DOMINION_CAPTURE_MAP_REGION_INFO_LIST { RegionId = req.RegionId };
        var regionRows = dominions.Rows.Where(row => req.RegionId == 0 || row.Int("DominionId") == req.RegionId);

        foreach (var row in regionRows)
        {
            var dominion = await dominions.FindAsync(row.Int("DominionId"));
            if (dominion is null || await dominions.OwnerAsync(dominion) is not { } owner) continue;

            response.DetailList.Add(new _capture_map_guild_detail_info
            {
                CaptureMapType = row.Int("Type"),
                WorldId = owner.WorldId,
                GuildUid = owner.Id,
                GuildName = owner.Name,
                GuildMark = (uint)owner.Mark,
                GuildMarkEdge = (uint)owner.MarkEdge,
                MasterName = owner.MasterName,
                TotalCombatPoint = await dominions.Guilds.TotalCombatPointAsync(owner.Id),
                CaptureMapColorId = dominion.CaptureMapColorId,
            });
        }

        await ctx.SendAsync(PacketType.WorldClientDominionCaptureMapRegionInfoList, response);
    }
}
