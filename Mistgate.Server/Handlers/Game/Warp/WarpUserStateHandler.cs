using Mistgate.Game.World;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Warp;

/// <summary>
/// CLIENT_GAME_WARP_USER_STATE -> GAME_CLIENT_WARP_USER_STATE: is_retry when the character is not placed in a zone yet.
/// </summary>
[Packet(PacketType.ClientGameWarpUserState)]
public sealed class WarpUserStateHandler(WorldService world) : PacketHandler<CLIENT_GAME_WARP_USER_STATE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_WARP_USER_STATE req)
    {
        var placed = ctx.Session.CharacterId is { } characterId && world.Find(characterId) is not null;

        var reply = new GAME_CLIENT_WARP_USER_STATE { IsRetry = !placed };
        await ctx.SendAsync(PacketType.GameClientWarpUserState, reply);
    }
}
