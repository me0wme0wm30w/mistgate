using Mistgate.Domain.Characters;
using Mistgate.Game.Accounts;
using Mistgate.Game.Characters;
using Mistgate.Game.Runtime;
using Mistgate.Game.Warp;
using Mistgate.Game.World;
using Mistgate.Game.WorldServers;
using Mistgate.Net.Handling;
using Mistgate.Protocol;
using CharacterRecord = Mistgate.Domain.Characters.Character;

namespace Mistgate.Server.Handlers.Game.Sync;

/// <summary>
/// CLIENT_GAME_RECONNECT_SYNC -> GAME_CLIENT_RECONNECT_SYNC: zone/stage and vitals after a reconnect. On a fresh
/// Gateway socket
/// (re-authenticated, no character selected yet) the account's last played character is resumed: the session is bound
/// to it
/// and, when it is not in the world any more, a warp to its saved position (GAME_CLIENT_WARP_READY) brings the client
/// back in
/// through the normal NOTIFY_WARP_READY -> END_LOADING flow instead of a restart. That re-entry is a login: while the
/// server drains, when the account is banned, or when an operator kick or ban came after this connection authenticated,
/// the connection is closed instead.
/// </summary>
[Packet(PacketType.ClientGameReconnectSync)]
public sealed class ReconnectSyncHandler(
    WorldService world,
    CharacterService characters,
    WarpService warps,
    WorldRegistry worlds,
    AccountService accounts,
    ServerDrainRegistry drain)
    : PacketHandler<CLIENT_GAME_RECONNECT_SYNC>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_RECONNECT_SYNC req)
    {
        await ResumeLastPlayedAsync(ctx);

        if (ctx.Session.CharacterId is not { } characterId
            || await characters.FindAsync(characterId) is not { } character)
        {
            return;
        }

        var player = world.Find(characterId);
        var rejoin = player is null || !ReferenceEquals(player.Session, ctx.Session);

        if (rejoin && await RejoinRefusalAsync(ctx, character) is not 0 and var refusal)
        {
            ctx.Log.LogWarning("reconnect sync: {Name} ({Id}) refused ({Error})", character.Name, characterId, (PacketError)refusal);
            ctx.Session.Close();
            return;
        }

        // The client checks zone uid + stage against its own; a mismatch drops it to the login screen.
        await ctx.SendAsync(PacketType.GameClientReconnectSync, BuildReply(character, player));

        if (rejoin)
        {
            var location = character.Location;
            await warps.WarpAsync(ctx, new WarpTarget(location.StageId, location.X, location.Y, location.Z));
        }
    }

    private async Task<int> RejoinRefusalAsync(PacketContext ctx, CharacterRecord character)
    {
        if (drain.LoginRefusal is not 0 and var draining)
        {
            return draining;
        }

        var account = await accounts.FindAsync(character.AccountId);

        if (account is null || account.KeysRevokedAt >= ctx.Session.AuthenticatedAt)
        {
            return (int)PacketError.AuthUnauthorized;
        }

        return AccountService.LoginRefusal(account);
    }

    private async Task ResumeLastPlayedAsync(PacketContext ctx)
    {
        if (ctx.Session.CharacterId is not null || ctx.Session.AccountId is not { } accountId) return;
        if (await characters.LastPlayedAsync(accountId) is not { } lastPlayed) return;

        ctx.Session.CharacterId = lastPlayed.Id;
        ctx.Session.WorldId ??= lastPlayed.WorldId;
    }

    private GAME_CLIENT_RECONNECT_SYNC BuildReply(CharacterRecord character, PlayerEntity? player)
    {
        var zoneUid = player?.ZoneUid
                      ?? worlds.ZoneUid(worlds.PlayWorldOf(character.Id, character.WorldId), character.Location.StageId);

        return new GAME_CLIENT_RECONNECT_SYNC
        {
            ZoneUid = (ulong)zoneUid,
            StageId = (uint)character.Location.StageId,
            Hp = (uint)Math.Max(1, player?.Hp ?? character.Vitals.Hp),
            Mana = (uint)character.Vitals.Mana,
            Vigor = (uint)character.Vitals.Vigor,
            Rage = (uint)character.Vitals.Rage,
        };
    }
}
