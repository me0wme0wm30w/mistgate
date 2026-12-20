using Mistgate.Game.Characters;
using Mistgate.Game.Warp;
using Mistgate.Game.World;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Warp;

/// <summary>
/// CLIENT_GAME_WARP_STATE_CHECK: the client asks whether its warp completed. When the character is not in any world
/// zone
/// (warp interrupted) the stored location is re-sent as a warp so the client can finish loading. No direct reply id.
/// </summary>
[Packet(PacketType.ClientGameWarpStateCheck)]
public sealed class WarpStateCheckHandler(WorldService world, WarpService warps, CharacterService characters)
    : PacketHandler<CLIENT_GAME_WARP_STATE_CHECK>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_WARP_STATE_CHECK req)
    {
        if (ctx.Session.CharacterId is not { } characterId || world.Find(characterId) is not null) return;
        if (await characters.FindAsync(characterId) is not { } character) return;

        ctx.Log.LogInformation("warp: state check for {Name} outside any zone, re-sending warp", character.Name);

        var location = character.Location;
        await warps.WarpAsync(ctx, new WarpTarget(location.StageId, location.X, location.Y, location.Z));
    }
}
