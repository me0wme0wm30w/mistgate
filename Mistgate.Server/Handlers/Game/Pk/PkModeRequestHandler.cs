using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Pk;

/// <summary>CLIENT_GAME_PK_MODE_REQUEST: the client asks for its current PK mode -> GAME_CLIENT_PK_MODE.</summary>
[Packet(PacketType.ClientGamePkModeRequest)]
public sealed class PkModeRequestHandler(ProfileService profiles) : PacketHandler<CLIENT_GAME_PK_MODE_REQUEST>
{
    private const int DefaultPkMode = 1;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_PK_MODE_REQUEST req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        var profile = await profiles.FindAsync(characterId);
        var mode = profile?.PlayerKillMode ?? DefaultPkMode;

        await ctx.SendAsync(PacketType.GameClientPkMode, new GAME_CLIENT_PK_MODE { PkMode = mode });
    }
}
