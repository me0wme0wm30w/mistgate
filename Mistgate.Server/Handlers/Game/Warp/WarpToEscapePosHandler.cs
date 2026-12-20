using Mistgate.Game.Characters;
using Mistgate.Game.Warp;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Warp;

/// <summary>
/// CLIENT_GAME_WARP_TO_ESCAPE_POS ("escape"/unstuck): warp to the saved escape position (set on entering a dungeon from
/// the field, updated on arriving in a field map), else the current stage's safe spot. 10 minute cooldown
/// (SYSTEM_DATA.CommonSafetyResetTime) shared with CLIENT_GAME_EMERGENCY_WARP; while it runs the answer is
/// GAME_CLIENT_WARP_FAIL with CASTING_EMERGENCY_WARP_COOL_TIME. (GAME_CLIENT_WARP_TO_ESCAPE_POS is not
/// client-receivable.)
/// </summary>
[Packet(PacketType.ClientGameWarpToEscapePos)]
public sealed class WarpToEscapePosHandler(WarpService warps, CharacterService characters)
    : PacketHandler<CLIENT_GAME_WARP_TO_ESCAPE_POS>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_WARP_TO_ESCAPE_POS req)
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

            var destination = await warps.EscapePositionAsync(characterId)
                              ?? warps.Escape(character.Location.StageId, character.ClassId);
            error = await warps.WarpAsync(ctx, destination);
        }

        if (error != 0)
        {
            var failure = new _packet_game_client_warp_fail { WarpUserUid = (ulong)characterId, FailReason = error };
            await ctx.SendAsync(PacketType.GameClientWarpFail, failure);
        }
    }
}
