using Mistgate.Game.World;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.User;

/// <summary>
/// CLIENT_GAME_REQUEST_REBIRTH_HELP: a dead player asks nearby players to revive it — GAME_CLIENT_HELP_REBIRTH to its
/// observers.
/// </summary>
[Packet(PacketType.ClientGameRequestRebirthHelp)]
public sealed class RequestRebirthHelpHandler(WorldService world) : PacketHandler<CLIENT_GAME_REQUEST_REBIRTH_HELP>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_REQUEST_REBIRTH_HELP req)
    {
        if (ctx.Session.CharacterId is not { } characterId || world.Find(characterId) is not { } player) return;

        var helpRequest = new GAME_CLIENT_HELP_REBIRTH
        {
            UserUid = (ulong)characterId,
            UserName = player.Name,
            UserPos = player.Position,
            ClassId = (uint)player.ClassId,
            UserLevel = (uint)player.Level,
        };
        await world.BroadcastAsync(player, PacketType.GameClientHelpRebirth, helpRequest);
    }
}
