using Mistgate.Game.PlayerKill;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Pk;

/// <summary>
/// CLIENT_GAME_PK_WANTED_LIST -> GAME_CLIENT_PK_WANTED_LIST: active bounties (list_type 1 = registered by me), biggest
/// prize first.
/// </summary>
[Packet(PacketType.ClientGamePkWantedList)]
public sealed class PkWantedListHandler(PlayerKillService playerKill) : PacketHandler<CLIENT_GAME_PK_WANTED_LIST>
{
    private const uint ListRegisteredByMe = 1;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_PK_WANTED_LIST req)
    {
        var registeredBy = req.ListType == ListRegisteredByMe ? ctx.Session.CharacterId : null;
        var bounties = await playerKill.WantedAsync((int)req.PageIndex, registeredBy);

        var reply = new GAME_CLIENT_PK_WANTED_LIST { PageIndex = req.PageIndex };
        reply.WantedList.AddRange(bounties);
        await ctx.SendAsync(PacketType.GameClientPkWantedList, reply);
    }
}
