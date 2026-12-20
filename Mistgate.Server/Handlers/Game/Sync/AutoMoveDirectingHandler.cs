using Mistgate.Game.World;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Sync;

/// <summary>
/// CLIENT_GAME_AUTO_MOVE_DIRECTING {index} -> GAME_CLIENT_AUTO_MOVE_DIRECTING to the player and its observers (scripted
/// auto-move).
/// </summary>
[Packet(PacketType.ClientGameAutoMoveDirecting)]
public sealed class AutoMoveDirectingHandler(WorldService world) : PacketHandler<CLIENT_GAME_AUTO_MOVE_DIRECTING>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_AUTO_MOVE_DIRECTING req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        var reply = new GAME_CLIENT_AUTO_MOVE_DIRECTING
        {
            EntityType = WorldService.EntityTypeUser,
            EntityUid = (ulong)characterId,
            AutoMoveId = req.Index,
        };
        await ctx.SendAsync(PacketType.GameClientAutoMoveDirecting, reply);

        if (world.Find(characterId) is { } player)
        {
            await world.BroadcastAsync(player, PacketType.GameClientAutoMoveDirecting, reply);
        }
    }
}
