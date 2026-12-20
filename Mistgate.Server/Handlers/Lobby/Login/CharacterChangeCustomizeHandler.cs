using Mistgate.Domain.Characters;
using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Lobby.Login;

/// <summary>
/// CLIENT_LOBBY_CHARACTER_CHANGE_CUSTOMIZE -> LOBBY_CLIENT_CHARACTER_CHANGE_CUSTOMIZE: re-customize one of the
/// account's characters.
/// </summary>
[Packet(PacketType.ClientLobbyCharacterChangeCustomize)]
public sealed class CharacterChangeCustomizeHandler(CharacterService characters, GameDbContext db)
    : PacketHandler<CLIENT_LOBBY_CHARACTER_CHANGE_CUSTOMIZE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_LOBBY_CHARACTER_CHANGE_CUSTOMIZE req)
    {
        var reply = new LOBBY_CLIENT_CHARACTER_CHANGE_CUSTOMIZE { CharacterUid = req.CharacterUid };
        var character = await characters.FindAsync((long)req.CharacterUid);

        if (character is null || character.AccountId != ctx.Session.AccountId)
        {
            reply.Result = (int)PacketError.CommonNotExistsCharacter;
        }
        else if (req.CustomizeList.Count == 0)
        {
            reply.Result = (int)PacketError.LoginCustomizeElementVlaue;
        }
        else
        {
            character.Customization = req.CustomizeList
                .Select(entry => new CustomizeEntry { Type = entry.Type, Value = entry.Value })
                .ToList();
            await db.SaveChangesAsync();
        }

        await ctx.SendAsync(PacketType.LobbyClientCharacterChangeCustomize, reply);
    }
}
