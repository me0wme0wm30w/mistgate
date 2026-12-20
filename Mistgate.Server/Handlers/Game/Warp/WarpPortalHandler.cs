using Mistgate.Game.Characters;
using Mistgate.Game.Warp;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Warp;

/// <summary>
/// CLIENT_GAME_WARP_PORTAL {portal_id}: walk through a map-to-map portal (PORTAL.PortalTriggerId -> WarpId =
/// WARP_LOCATION,
/// else ArrivalStageId's arrival point) and warp (WARP_READY -> NOTIFY_WARP_READY -> WARP_START -> END_LOADING; the
/// destination zone's monsters and objects appear on arrival). PORTAL.EnableLevel is enforced. GAME_CLIENT_WARP_FAIL
/// when
/// unknown / not allowed.
/// </summary>
[Packet(PacketType.ClientGameWarpPortal)]
public sealed class WarpPortalHandler(WarpService warps, CharacterService characters, GameTables data)
    : PacketHandler<_packet_c_warp_portal>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_warp_portal req)
    {
        var target = warps.Portal((int)req.PortalId);
        var portal = data.Table("PORTAL").Find("PortalTriggerId", req.PortalId);

        int error;
        if (target is null)
        {
            error = (int)PacketError.WarpWrongLocationId;
        }
        else if (await IsBelowEnableLevelAsync(ctx, portal))
        {
            error = (int)PacketError.WarpNotEnoughLevel;
        }
        else
        {
            error = await warps.WarpAsync(ctx, target);
        }

        if (error != 0)
        {
            var failure = new _packet_game_client_warp_fail
            {
                WarpUserUid = (ulong)(ctx.Session.CharacterId ?? 0),
                FailReason = error,
            };
            await ctx.SendAsync(PacketType.GameClientWarpFail, failure);
        }
    }

    private async Task<bool> IsBelowEnableLevelAsync(PacketContext ctx, CsvRow? portal)
    {
        var enableLevel = portal?.Int("EnableLevel") ?? 0;
        if (enableLevel <= 0) return false;

        return ctx.Session.CharacterId is { } characterId
               && await characters.FindAsync(characterId) is { } character
               && character.Level < enableLevel;
    }
}
