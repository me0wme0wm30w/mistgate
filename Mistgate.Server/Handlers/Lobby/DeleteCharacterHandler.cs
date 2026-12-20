using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Lobby;

/// <summary>CLIENT_LOBBY_CHARACTER_DELETE -> LOBBY_CLIENT_CHARACTER_DELETE (soft delete).</summary>
[Packet(PacketType.ClientLobbyCharacterDelete)]
public sealed class DeleteCharacterHandler(CharacterService characters) : PacketHandler<CLIENT_LOBBY_CHARACTER_DELETE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_LOBBY_CHARACTER_DELETE req)
    {
        if (ctx.Session.AccountId is { } accountId)
        {
            await characters.DeleteAsync(accountId, (long)req.CharacterUid);
        }

        await ctx.SendAsync(new LOBBY_CLIENT_CHARACTER_DELETE
        {
            CharacterUid = req.CharacterUid,
            DelTime = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
        });
    }
}
