using Mistgate.Domain.Dominions;
using Mistgate.Game.Dominions;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Dominion;

/// <summary>
/// CLIENT_WORLD_DOMINION_TITLE_LIST -> WORLD_CLIENT_DOMINION_TITLE_LIST. Current title holders of a dominion.
/// </summary>
[Packet(PacketType.ClientWorldDominionTitleList)]
public sealed class DominionTitleListHandler(DominionService dominions)
    : PacketHandler<CLIENT_WORLD_DOMINION_TITLE_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_DOMINION_TITLE_LIST req)
    {
        var titles = await dominions.AppointmentsAsync(req.DominionTid, DominionAppointmentKind.Title);

        var response = new WORLD_CLIENT_DOMINION_TITLE_LIST { DominionTid = req.DominionTid };
        response.DominionTitleList.AddRange(titles.Select(title => new _dominion_title_info
        {
            TitleId = title.Tid,
            TitleUserUid = (ulong)title.TargetId,
            TitleUserName = title.TargetName,
        }));

        await ctx.SendAsync(PacketType.WorldClientDominionTitleList, response);
    }
}
