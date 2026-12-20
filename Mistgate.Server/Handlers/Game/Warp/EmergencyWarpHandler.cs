using Mistgate.Game.Characters;
using Mistgate.Game.Warp;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Warp;

/// <summary>
/// CLIENT_GAME_EMERGENCY_WARP: emergency escape to the safe spot of the current stage (REVIVAL safety warp / return
/// warp /
/// class start). Shares the 10 minute escape cooldown (CASTING_EMERGENCY_WARP_COOL_TIME via GAME_CLIENT_WARP_FAIL).
/// </summary>
[Packet(PacketType.ClientGameEmergencyWarp)]
public sealed class EmergencyWarpHandler(WarpService warps, CharacterService characters)
    : PacketHandler<CLIENT_GAME_EMERGENCY_WARP>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_EMERGENCY_WARP req)
    {
        if (ctx.Session.CharacterId is not { } characterId
            || await characters.FindAsync(characterId) is not { } character)
        {
            return;
        }

        int error;
        if (await warps.EscapeCooldownLeftAsync(characterId) > 0)
        {
            error = (int)PacketError.CastingEmergencyWarpCoolTime;
        }
        else
        {
            await warps.MarkEscapeUsedAsync(characterId);
            error = await warps.WarpAsync(ctx, warps.Escape(character.Location.StageId, character.ClassId));
        }

        if (error != 0)
        {
            var failure = new _packet_game_client_warp_fail { WarpUserUid = (ulong)characterId, FailReason = error };
            await ctx.SendAsync(PacketType.GameClientWarpFail, failure);
        }
    }
}
