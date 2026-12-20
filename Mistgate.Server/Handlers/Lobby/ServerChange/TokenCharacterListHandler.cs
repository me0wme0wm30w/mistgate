using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Characters;
using Mistgate.Game.Costs;
using Mistgate.Net.Handling;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Lobby.ServerChange;

/// <summary>
/// CLIENT_LOBBY_TOKEN_CHARACTER_LIST -> LOBBY_CLIENT_TOKEN_CHARACTER_LIST: the account's characters (token id =
/// character uid) with gold.
/// </summary>
[Packet(PacketType.ClientLobbyTokenCharacterList)]
public sealed class TokenCharacterListHandler(GameDbContext db) : PacketHandler<CLIENT_LOBBY_TOKEN_CHARACTER_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_LOBBY_TOKEN_CHARACTER_LIST req)
    {
        var accountId = ctx.Session.AccountId ?? (long)req.AccountUid;

        var characters = await db.Characters.AsNoTracking()
            .Include(character => character.Currencies)
            .Where(character => character.AccountId == accountId && character.DeletedAt == null)
            .OrderBy(character => character.Slot)
            .ToListAsync();

        var reply = new LOBBY_CLIENT_TOKEN_CHARACTER_LIST { AccountUid = (ulong)accountId };
        reply.CharacterList.AddRange(characters.Select(TokenInfo));

        await ctx.SendAsync(PacketType.LobbyClientTokenCharacterList, reply);
    }

    private static TOKEN_CHARACTER_INFO TokenInfo(Character character)
    {
        var copper = character.Currencies.FirstOrDefault(currency => currency.CostSubType == MoneyId.Copper)?.Amount ?? 0;

        return new TOKEN_CHARACTER_INFO
        {
            TokenId = (ulong)character.Id,
            WorldId = character.WorldId,
            CharacterUid = (ulong)character.Id,
            CharacterName = character.Name,
            CharacterLevel = character.Level,
            ClassId = character.ClassId,
            Money = (ulong)Math.Max(0, copper),
        };
    }
}
