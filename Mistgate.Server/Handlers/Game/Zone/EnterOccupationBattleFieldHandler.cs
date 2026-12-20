using Mistgate.Game.GuildWars.Battlefields;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Zone;

/// <summary>
/// CLIENT_GAME_ENTER_OCCUPATION_BATTLE_FIELD {occupation_id}: the castle siege's "Enter Castle Siege" button (client
/// warp
/// type Occupation_Enter; occupation_id = GUILD_WAR_SIEGE.SiegeId, the siege stage id is accepted too). Only at siege
/// status 5 (ready) / 6 (battle) and not in the battle's last 10 minutes; the guild must be the defender or the
/// attacker.
/// Errors come back as GAME_CLIENT_WARP_FAIL (fail_reason = WARP_FAIL_SIEGE_TIME,
/// SIEGE_ZONE_ENTER_FAIL_BY_NOT_BATTLE_GUILD...); on success the warp to the battlefield's instance zone runs
/// (WARP_READY -> END_LOADING -> GAME_CLIENT_NTF_SIEGE_ZONE_ENTER_INFO, GuildWarEntryService.OnEnteredAsync).
/// (GUILD_WAR_OCCUPATION, the later occupation content, has no stages in the current STAGE table.)
/// </summary>
[Packet(PacketType.ClientGameEnterOccupationBattleField)]
public sealed class EnterOccupationBattleFieldHandler(GuildWarEntryService entry)
    : PacketHandler<CLIENT_GAME_ENTER_OCCUPATION_BATTLE_FIELD>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_ENTER_OCCUPATION_BATTLE_FIELD req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        var error = await entry.EnterSiegeAsync(ctx, req.OccupationId);

        if (error != 0)
        {
            var failure = new _packet_game_client_warp_fail { WarpUserUid = (ulong)characterId, FailReason = error };
            await ctx.SendAsync(PacketType.GameClientWarpFail, failure);
        }
    }
}
