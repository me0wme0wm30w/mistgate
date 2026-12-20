using Mistgate.Game.Growth;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Scripturehall;

/// <summary>
/// CLIENT_GAME_SCRIPTUREHALL_DATA -> GAME_CLIENT_SCRIPTUREHALL_DATA: registered material per collection,
/// complete/reward flags.
/// </summary>
[Packet(PacketType.ClientGameScripturehallData)]
public sealed class ScripturehallDataHandler(ScripturehallService hall) : PacketHandler<CLIENT_GAME_SCRIPTUREHALL_DATA>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_SCRIPTUREHALL_DATA req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        var reply = new GAME_CLIENT_SCRIPTUREHALL_DATA();
        reply.List.AddRange(await hall.AllAsync(characterId));

        await ctx.SendAsync(PacketType.GameClientScripturehallData, reply);
    }
}
