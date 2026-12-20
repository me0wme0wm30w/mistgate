using Mistgate.Game.Dominions;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Dominion;

/// <summary>
/// CLIENT_WORLD_DOMINION_CAPTURE_MAP_TOTAL_INFO_LIST -> WORLD_CLIENT_DOMINION_CAPTURE_MAP_TOTAL_INFO_LIST. Every
/// occupiable dominion with owner world / color.
/// </summary>
[Packet(PacketType.ClientWorldDominionCaptureMapTotalInfoList)]
public sealed class DominionCaptureMapTotalInfoListHandler(DominionService dominions)
    : PacketHandler<CLIENT_WORLD_DOMINION_CAPTURE_MAP_TOTAL_INFO_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_DOMINION_CAPTURE_MAP_TOTAL_INFO_LIST req)
    {
        var response = new WORLD_CLIENT_DOMINION_CAPTURE_MAP_TOTAL_INFO_LIST();
        var shownRows = dominions.Rows.Where(row => row.Int("IsShow") > 0);

        foreach (var row in shownRows)
        {
            var dominion = await dominions.FindAsync(row.Int("DominionId"));
            var owner = dominion is null ? null : await dominions.OwnerAsync(dominion);

            response.SimpleList.Add(new _capture_map_guild_simple_info
            {
                CaptureMapType = row.Int("Type"),
                RegionId = row.Int("DominionId"),
                WorldId = owner?.WorldId ?? 0,
                CaptureMapColorId = dominion?.CaptureMapColorId ?? 0,
            });
        }

        await ctx.SendAsync(PacketType.WorldClientDominionCaptureMapTotalInfoList, response);
    }
}
