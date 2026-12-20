using Mistgate.Game.GuildWars.Battlefields;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.User;

/// <summary>
/// CLIENT_GAME_GUILD_WAR_MONSTER_INTERACTION_ACTION {uid, action_type}: use a war monster (own sabuk outpost = warp to
/// it)
/// (no reply: the client ignores the GAME_CLIENT_* counterpart).
/// </summary>
[Packet(PacketType.ClientGameGuildWarMonsterInteractionAction)]
public sealed class GuildWarMonsterInteractionActionHandler(GuildWarEntryService entry)
    : PacketHandler<CLIENT_GAME_GUILD_WAR_MONSTER_INTERACTION_ACTION>
{
    public override Task HandleAsync(PacketContext ctx, CLIENT_GAME_GUILD_WAR_MONSTER_INTERACTION_ACTION req) =>
        entry.InteractAsync(ctx, req.Uid, req.ActionType);
}
