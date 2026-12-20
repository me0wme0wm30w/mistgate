using Mistgate.Game.GuildWars;
using Mistgate.Game.GuildWars.Battlefields;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Zone;

/// <summary>
/// CLIENT_GAME_ENTER_PLUNDER_BATTLE_FIELD {plunder_tid}: enter the plunder (defender = Defender_DominionId owner,
/// attackers
/// ranked within ReqOffenseGuildRanking). Errors come back as GAME_CLIENT_WARP_FAIL (fail_reason = the war's
/// PacketError,
/// e.g. not open / guild not selected); on success the warp to the battlefield's instance zone runs (WARP_READY ->
/// END_LOADING -> *_ZONE_ENTER_INFO, GuildWarEntryService.OnEnteredAsync).
/// </summary>
[Packet(PacketType.ClientGameEnterPlunderBattleField)]
public sealed class EnterPlunderBattleFieldHandler(GuildWarEntryService entry)
    : PacketHandler<CLIENT_GAME_ENTER_PLUNDER_BATTLE_FIELD>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_ENTER_PLUNDER_BATTLE_FIELD req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        var error = await entry.EnterAsync(ctx, GuildWarKind.Plunder, (int)req.PlunderTid);

        if (error != 0)
        {
            var failure = new _packet_game_client_warp_fail { WarpUserUid = (ulong)characterId, FailReason = error };
            await ctx.SendAsync(PacketType.GameClientWarpFail, failure);
        }
    }
}
