using Mistgate.Game.GuildWars.Battlefields;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.User;

/// <summary>
/// CLIENT_GAME_CLOSE_GUILD_WAR_MONSTER_INTERACTION {uid}: the interaction window of a war monster closed (no reply: the
/// client
/// ignores the GAME_CLIENT_* counterpart).
/// </summary>
[Packet(PacketType.ClientGameCloseGuildWarMonsterInteraction)]
public sealed class CloseGuildWarMonsterInteractionHandler(GuildWarEntryService entry)
    : PacketHandler<CLIENT_GAME_CLOSE_GUILD_WAR_MONSTER_INTERACTION>
{
    public override Task HandleAsync(PacketContext ctx, CLIENT_GAME_CLOSE_GUILD_WAR_MONSTER_INTERACTION req) =>
        entry.InteractAsync(ctx, req.Uid, 0, close: true);
}
