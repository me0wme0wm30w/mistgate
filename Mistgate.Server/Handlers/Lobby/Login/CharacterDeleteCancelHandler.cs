using Microsoft.EntityFrameworkCore;
using Mistgate.Net.Handling;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Lobby.Login;

/// <summary>
/// CLIENT_LOBBY_CHARACTER_DELETE_CANCEL -> LOBBY_CLIENT_CHARACTER_DELETE_CANCEL: undo a pending (soft) character
/// deletion.
/// </summary>
[Packet(PacketType.ClientLobbyCharacterDeleteCancel)]
public sealed class CharacterDeleteCancelHandler(GameDbContext db) : PacketHandler<CLIENT_LOBBY_CHARACTER_DELETE_CANCEL>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_LOBBY_CHARACTER_DELETE_CANCEL req)
    {
        var accountId = ctx.Session.AccountId ?? (long)req.AccountUid;
        var character = await db.Characters.FirstOrDefaultAsync(candidate =>
            candidate.Id == (long)req.CharacterUid && candidate.AccountId == accountId);

        if (character is null || character.DeletedAt is null)
        {
            ctx.Log.LogWarning("lobby: delete cancel for unknown/not-deleted character {Id}", req.CharacterUid);
            await ctx.SendAsync(PacketType.LobbyClientCharacterDeleteCancel, new LOBBY_CLIENT_CHARACTER_DELETE_CANCEL());
            return;
        }

        character.DeletedAt = null;
        await db.SaveChangesAsync();

        await ctx.SendAsync(
            PacketType.LobbyClientCharacterDeleteCancel,
            new LOBBY_CLIENT_CHARACTER_DELETE_CANCEL { CharacterUid = req.CharacterUid });
    }
}
