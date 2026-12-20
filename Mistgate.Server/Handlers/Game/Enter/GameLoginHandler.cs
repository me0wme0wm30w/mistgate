using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Enter;

/// <summary>
/// CLIENT_GAME_LOGIN (_packet_c_login {uid}) -> GAME_CLIENT_LOGIN. Used by clients that reconnect for the game server.
/// Selects one of the authenticated account's own characters; any other id is refused.
/// </summary>
[Packet(PacketType.ClientGameLogin)]
public sealed class GameLoginHandler(CharacterService characters) : PacketHandler<_packet_c_login>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_login req)
    {
        var found = await characters.FindAsync((long)req.Uid);
        var character = found is not null && found.AccountId == ctx.Session.AccountId ? found : null;
        if (character is not null)
        {
            ctx.Session.CharacterId = character.Id;
        }

        ctx.Log.LogInformation(
            "game: login character {Id} ({Name}) -> {Ok}",
            req.Uid,
            character?.Name,
            character is not null);

        await ctx.SendAsync(
            PacketType.GameClientLogin,
            new _packet_s_login { Result = character is null ? (int)PacketError.LoginNotExistCharacter : 0 });
    }
}
