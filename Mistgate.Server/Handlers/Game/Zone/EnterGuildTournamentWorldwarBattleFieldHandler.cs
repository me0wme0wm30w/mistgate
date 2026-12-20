using Mistgate.Game.GuildWars;
using Mistgate.Game.GuildWars.Battlefields;
using Mistgate.Game.GuildWars.Tournament;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Zone;

/// <summary>
/// CLIENT_GAME_ENTER_GUILD_TOURNAMENT_WORLDWAR_BATTLE_FIELD: enter the guild's cross-server (world war) tournament
/// match.
/// Errors come back as GAME_CLIENT_WARP_FAIL (fail_reason = the war's PacketError, e.g. not open / guild not selected);
/// on
/// success the warp to the battlefield's instance zone runs (WARP_READY -> END_LOADING -> *_ZONE_ENTER_INFO,
/// GuildWarEntryService.OnEnteredAsync).
/// </summary>
[Packet(PacketType.ClientGameEnterGuildTournamentWorldwarBattleField)]
public sealed class EnterGuildTournamentWorldwarBattleFieldHandler(GuildWarEntryService entry)
    : PacketHandler<CLIENT_GAME_ENTER_GUILD_TOURNAMENT_WORLDWAR_BATTLE_FIELD>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_ENTER_GUILD_TOURNAMENT_WORLDWAR_BATTLE_FIELD req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        var error = await entry.EnterAsync(ctx, GuildWarKind.Tournament, GuildTournamentService.SiteId);

        if (error != 0)
        {
            var failure = new _packet_game_client_warp_fail { WarpUserUid = (ulong)characterId, FailReason = error };
            await ctx.SendAsync(PacketType.GameClientWarpFail, failure);
        }
    }
}
