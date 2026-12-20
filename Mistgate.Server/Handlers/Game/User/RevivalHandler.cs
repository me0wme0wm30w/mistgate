using Mistgate.Game.Arena;
using Mistgate.Game.Combat;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.User;

/// <summary>
/// CLIENT_GAME_REVIVAL {type}: revive with full HP/mana (<see cref="PlayerRevivalService"/>). Type 0 revives in place;
/// any other type (safe revival) also warps to the stage's safe spot. Replies GAME_CLIENT_REVIVAL_RESULT and broadcasts
/// GAME_CLIENT_BROADCAST_REVIVAL. An Arena fighter who fell stays down until the next round brings everyone back
/// (<see cref="ArenaMatchRegistry"/>): its request is refused ("Cannot be used right now").
/// </summary>
[Packet(PacketType.ClientGameRevival)]
public sealed class RevivalHandler(PlayerRevivalService revival, ArenaMatchRegistry arena) : PacketHandler<_packet_c_revival>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_revival req)
    {
        if (ctx.Session.CharacterId is { } characterId && arena.HoldsDown(characterId))
        {
            var refused = new _packet_game_client_revival_result
            {
                RevivalResult = (uint)PacketError.CommonTryAgainInAFewMinutes,
                RevivedType = req.Type,
                RevivedUid = characterId,
            };
            await ctx.SendAsync(PacketType.GameClientRevivalResult, refused);
            return;
        }

        await revival.ReviveAsync(ctx, req.Type);
    }
}
