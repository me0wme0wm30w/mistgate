using Mistgate.Game.GuildWars.Battlefields;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.User;

/// <summary>
/// CLIENT_GAME_GUILD_WAR_MONSTER_INTERACTION {uid}: a player opens the interaction of a war monster
/// (GuildWarEntryService.InteractAsync) (no reply: the client ignores the GAME_CLIENT_* counterpart).
/// </summary>
[Packet(PacketType.ClientGameGuildWarMonsterInteraction)]
public sealed class GuildWarMonsterInteractionHandler(GuildWarEntryService entry)
    : PacketHandler<CLIENT_GAME_GUILD_WAR_MONSTER_INTERACTION>
{
    public override Task HandleAsync(PacketContext ctx, CLIENT_GAME_GUILD_WAR_MONSTER_INTERACTION req) =>
        entry.InteractAsync(ctx, req.Uid, 0);
}
