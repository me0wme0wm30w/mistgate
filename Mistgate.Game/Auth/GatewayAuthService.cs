using Microsoft.EntityFrameworkCore;
using Mistgate.Config;
using Mistgate.Game.WorldServers;
using Mistgate.Persistence;

namespace Mistgate.Game.Auth;

/// <summary>
/// Who the first packet on a new Gateway socket (CLIENT_GAME_AUTH) authenticates. Accepted, in this order:
/// <list type="number">
/// <item>the account's world-select key (FRONT_CLIENT_SELECT_WORLD, character 0), checked by its signature for the
/// presented account: the client presents it on its first Gateway login and again on every later one (back to
/// character select, server transfer), so it stays valid for <see cref="HeldKeyMaxAge"/> unless an operator kick or
/// ban revoked it (Account.KeysRevokedAt);</item>
/// <item>any other key handed out by this server for the presented account, redeemed once
/// (<see cref="AuthTickets.RedeemAsync"/>), not revoked;</item>
/// <item>such a key when its stored copy is gone (a restart lost it): it is checked against its signature for the
/// presented account and its characters while it is younger than <see cref="AuthTickets.Lifetime"/>, and is marked
/// used so it logs in once (<see cref="AuthTickets.SpendAsync"/>);</item>
/// <item>a pending transit of the account, when the client presents a key it holds for it (<see cref="HoldsKeyAsync"/>).</item>
/// </list>
/// With a key, a pending transit that is newer than the key decides the world. Anything else is refused (null).
/// </summary>
public sealed class GatewayAuthService(AuthTickets tickets, GameDbContext db, WorldRegistry worlds, ServerConfig config)
{
    /// <summary>How old the key a departing client holds may be when it comes back on a transit.</summary>
    public static readonly TimeSpan HeldKeyMaxAge = TimeSpan.FromDays(7);

    public async Task<GatewayLogin?> AuthenticateAsync(long accountUid, string authKey)
    {
        if (await VerifyWorldKeyAsync(accountUid, authKey) is { } worldKey)
        {
            return await KeyLoginAsync(worldKey);
        }

        var ticket = await tickets.RedeemAsync(authKey) ?? await VerifyRestartedAsync(accountUid, authKey);
        if (ticket is not null)
        {
            var foreign = accountUid != 0 && ticket.AccountId != accountUid;

            return foreign || await RevokedAsync(ticket) ? null : await KeyLoginAsync(ticket);
        }

        return await worlds.TransitOfAsync(accountUid) is { } transit && await HoldsKeyAsync(transit, authKey)
            ? GatewayLogin.On(transit)
            : null;
    }

    /// <summary>
    /// A login with a key. A key handed out no later than the account's pending transit is the departing client's own
    /// (it still holds its last select key): the transit decides the world. A newer key is a fresh login.
    /// </summary>
    private async Task<GatewayLogin> KeyLoginAsync(AuthTicket ticket)
    {
        var transit = await worlds.TransitOfAsync(ticket.AccountId);

        return transit is not null && ticket.IssuedAt <= transit.IssuedAt
            ? GatewayLogin.On(transit)
            : GatewayLogin.From(ticket);
    }

    /// <summary>The presented account's world-select key (character 0) on any world, not revoked, within its age.</summary>
    private async Task<AuthTicket?> VerifyWorldKeyAsync(long accountUid, string authKey)
    {
        if (accountUid == 0 || AuthTickets.IssuedAt(authKey) is not { } issuedAt)
        {
            return null;
        }

        var revokedAt = await RevokedAtAsync(accountUid);
        var worldId = WorldIds().FirstOrDefault(candidate =>
            tickets.Verify(authKey, accountUid, 0, candidate, HeldKeyMaxAge, revokedAt));

        return worldId == 0
            ? null
            : new AuthTicket(accountUid, null, DateTime.UtcNow + AuthTickets.Lifetime, worldId, issuedAt);
    }

    /// <summary>The key was handed out no later than an operator kick or ban of its account.</summary>
    private async Task<bool> RevokedAsync(AuthTicket ticket) =>
        await RevokedAtAsync(ticket.AccountId) is { } revokedAt && ticket.IssuedAt <= UnixTime.Seconds(revokedAt);

    /// <summary>A key whose stored copy is gone, accepted once by its signature while young.</summary>
    private async Task<AuthTicket?> VerifyRestartedAsync(long accountUid, string authKey)
    {
        if (accountUid == 0 || !tickets.IsFresh(authKey))
        {
            return null;
        }

        return await VerifySignedAsync(accountUid, authKey) is { } signed && await tickets.SpendAsync(authKey)
            ? signed
            : null;
    }

    /// <summary>
    /// True when <paramref name="authKey"/> was handed out for the transit's account and character (on any world, at
    /// most <see cref="HeldKeyMaxAge"/> ago, not revoked by an operator kick or ban).
    /// </summary>
    public Task<bool> HoldsKeyAsync(WorldTransit transit, string authKey) =>
        HoldsKeyAsync(transit.AccountId, transit.CharacterId, authKey);

    /// <summary>
    /// The same check for a character of the account (null = any of its characters; a return home without a pending
    /// transit, e.g. after a restart), at most <paramref name="maxAge"/> old (default <see cref="HeldKeyMaxAge"/>). The
    /// account's world-select key (character 0) counts too: the client presents it on every Gateway login.
    /// </summary>
    public async Task<bool> HoldsKeyAsync(long accountId, long? characterId, string authKey, TimeSpan? maxAge = null)
    {
        if (accountId == 0 || string.IsNullOrEmpty(authKey))
        {
            return false;
        }

        var characters = await db.Characters
            .AsNoTracking()
            .Where(character => character.AccountId == accountId && character.DeletedAt == null)
            .Select(character => new { character.Id, character.WorldId })
            .ToListAsync();

        var revokedAt = await RevokedAtAsync(accountId);
        var worldIds = WorldIds().Concat(characters.Select(character => character.WorldId)).Distinct().ToList();
        var characterIds = characters
            .Where(character => characterId == null || character.Id == characterId)
            .Select(character => character.Id)
            .Prepend(0L);

        var candidates =
            from candidateCharacter in characterIds
            from worldId in worldIds
            select (CharacterId: candidateCharacter, WorldId: worldId);

        return candidates.Any(candidate => tickets.Verify(
            authKey, accountId, candidate.CharacterId, candidate.WorldId, maxAge ?? HeldKeyMaxAge, revokedAt));
    }

    /// <summary>
    /// The key checked statelessly: every world (the Domination world and the characters' worlds too) for a world-select
    /// key, every character of the account for a character-select key.
    /// </summary>
    private async Task<AuthTicket?> VerifySignedAsync(long accountId, string authKey)
    {
        var characters = await db.Characters
            .AsNoTracking()
            .Where(character => character.AccountId == accountId && character.DeletedAt == null)
            .Select(character => new { character.Id, character.WorldId })
            .ToListAsync();

        var revokedAt = await RevokedAtAsync(accountId);
        var worldIds = WorldIds().Concat(characters.Select(character => character.WorldId)).Distinct().ToList();

        var candidates =
            from worldId in worldIds
            from characterId in characters.Select(character => character.Id).Prepend(0L)
            select (WorldId: worldId, CharacterId: characterId);

        foreach (var (worldId, characterId) in candidates)
        {
            if (tickets.Verify(authKey, accountId, characterId, worldId, AuthTickets.Lifetime, revokedAt))
            {
                long? selected = characterId == 0 ? null : characterId;

                var issuedAt = AuthTickets.IssuedAt(authKey) ?? 0;

                return new AuthTicket(accountId, selected, DateTime.UtcNow + AuthTickets.Lifetime, worldId, issuedAt);
            }
        }

        return null;
    }

    /// <summary>Every world a key may be handed out for: the configured worlds and the Domination world.</summary>
    private IEnumerable<int> WorldIds() => worlds.All.Select(world => world.Id).Append(config.ConquerWorldId).Distinct();

    private Task<DateTime?> RevokedAtAsync(long accountId) =>
        db.Accounts
            .Where(account => account.Id == accountId)
            .Select(account => account.KeysRevokedAt)
            .FirstOrDefaultAsync();
}
