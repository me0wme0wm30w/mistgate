using Mistgate.Game.Characters;
using Mistgate.Game.World;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Logout;

/// <summary>
/// CLIENT_GAME_REQUEST_LOGOUT {request_type}: save the live position, leave the world zone (others get DISAPPEAR) and
/// confirm with GAME_CLIENT_SUCCESS_LOGOUT.
/// </summary>
[Packet(PacketType.ClientGameRequestLogout)]
public sealed class RequestLogoutHandler(WorldService world, CharacterService characters)
    : PacketHandler<CLIENT_GAME_REQUEST_LOGOUT>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_REQUEST_LOGOUT req)
    {
        if (ctx.Session.CharacterId is { } characterId && world.Find(characterId) is { } player)
        {
            if (player.Position is { } position && (position.X != 0 || position.Y != 0 || position.Z != 0))
            {
                await characters.SaveLocationAsync(characterId, position.X, position.Y, position.Z);
            }

            await world.LeaveAsync(player, reason: 0);
        }

        await ctx.SendAsync(
            PacketType.GameClientSuccessLogout,
            new GAME_CLIENT_SUCCESS_LOGOUT { RequestType = req.RequestType });
    }
}
