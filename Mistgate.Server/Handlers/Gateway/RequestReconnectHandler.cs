using Mistgate.Domain.Accounts;
using Mistgate.Domain.Characters;
using Mistgate.Game.Accounts;
using Mistgate.Game.Auth;
using Mistgate.Game.Characters;
using Mistgate.Game.Runtime;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Gateway;

/// <summary>
/// CLIENT_GAME_REQUEST_RECONNECT {reconnect_user_uid = character id, auth_key = the WORLD_CLIENT_SELECT_CHARACTER key}:
/// first packet on a new Gateway socket after the connection dropped (server restart/deploy, network loss); sent by the
/// client's reconnect logic.
/// Client flow:
///   success -> GAME_CLIENT_RECONNECT_COMPLETE {uid} (the client sends CLIENT_GAME_RECONNECT_SYNC)
///              -> <see cref="Game.Sync.ReconnectSyncHandler"/> answers GAME_CLIENT_RECONNECT_SYNC
///              (client checks zone uid + stage) and re-enters the world through a same-stage warp.
///   failure -> GAME_CLIENT_RECONNECT_RESULT {uid, error_id} (the client returns to the login screen).
/// The key is checked statelessly (<see cref="GatewayAuthService.HoldsKeyAsync(long, long?, string, TimeSpan?)"/>) so
/// it survives a server restart; it may have been handed out on any world (a character visiting another world holds
/// that world's key). Keys handed out before an operator kick or ban (Account.KeysRevokedAt) are refused, and so is a
/// banned account (AUTH_ACCOUNT_BLOCK).
/// While the server drains the connection is closed without an answer: an answer would send the client to the login
/// screen, a dropped connection lets its reconnect logic try again, which reaches the restarted server.
/// </summary>
[Packet(PacketType.ClientGameRequestReconnect)]
[BeforeAuth]
public sealed class RequestReconnectHandler(
    GatewayAuthService gatewayAuth,
    CharacterService characters,
    AccountService accounts,
    ServerDrainRegistry drain)
    : PacketHandler<_packet_client_game_request_reconnect>
{
    private static readonly TimeSpan MaxKeyAge = TimeSpan.FromHours(12);

    public override async Task HandleAsync(PacketContext ctx, _packet_client_game_request_reconnect req)
    {
        if (drain.Draining)
        {
            ctx.Log.LogInformation("reconnect: character {Id} dropped while the server drains", req.ReconnectUserUid);
            ctx.Session.Close();
            return;
        }

        var character = await characters.FindAsync((long)req.ReconnectUserUid);
        var account = character is null ? null : await accounts.FindAsync(character.AccountId);

        if (await RefusalAsync(character, account, req.AuthKey) is { } error)
        {
            ctx.Log.LogWarning("reconnect: character {Id} refused ({Error})", req.ReconnectUserUid, (PacketError)error);
            await ctx.SendAsync(PacketType.GameClientReconnectResult, new _packet_game_client_reconnect_result
            {
                ReconnectUserUid = req.ReconnectUserUid,
                ErrorId = error,
            });
            return;
        }

        ctx.Session.AccountId = character!.AccountId;
        ctx.Session.CharacterId = character.Id;
        ctx.Session.WorldId = character.WorldId;
        ctx.Log.LogInformation("reconnect: {Name} ({Id}) resumed on a new socket", character.Name, character.Id);

        await ctx.SendAsync(
            PacketType.GameClientReconnectComplete,
            new _packet_game_client_reconnect_complete { ReconnectUserUid = req.ReconnectUserUid });
    }

    private async Task<int?> RefusalAsync(Character? character, Account? account, string authKey)
    {
        if (character is null || account is null)
        {
            return (int)PacketError.LoginReconnectNotExistUser;
        }

        if (AccountService.LoginRefusal(account) is not 0 and var banned)
        {
            return banned;
        }

        var keyValid = await gatewayAuth.HoldsKeyAsync(character.AccountId, character.Id, authKey, MaxKeyAge);

        return keyValid ? null : (int)PacketError.LoginReconnectWrongAuthkeyUser;
    }
}
