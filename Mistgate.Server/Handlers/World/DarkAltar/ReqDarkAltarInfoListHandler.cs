using Mistgate.Game.GuildWars.Altars;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.DarkAltar;

/// <summary>
/// CLIENT_WORLD_REQ_DARK_ALTAR_INFO_LIST -> WORLD_CLIENT_ACK_DARK_ALTAR_INFO_LIST. Every dark altar (DARKALTAR) as
/// the caller's world sees it: calendar status, battle start and regeneration time.
/// </summary>
[Packet(PacketType.ClientWorldReqDarkAltarInfoList)]
public sealed class ReqDarkAltarInfoListHandler(GameTables data, DarkAltarWarService darkAltars)
    : PacketHandler<CLIENT_WORLD_REQ_DARK_ALTAR_INFO_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_REQ_DARK_ALTAR_INFO_LIST req)
    {
        var altarRows = data.Table("DARKALTAR").Rows;

        var response = new WORLD_CLIENT_ACK_DARK_ALTAR_INFO_LIST();
        foreach (var row in altarRows)
        {
            response.DarkAltarInfoList.Add(await darkAltars.InfoAsync(row, ctx.Session.WorldId ?? 0));
        }

        await ctx.SendAsync(PacketType.WorldClientAckDarkAltarInfoList, response);
    }
}
