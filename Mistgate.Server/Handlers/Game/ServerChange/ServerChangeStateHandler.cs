using Mistgate.Game.Characters;
using Mistgate.Game.WorldServers;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.ServerChange;

/// <summary>
/// CLIENT_GAME_SERVER_CHANGE_STATE -> GAME_CLIENT_SERVER_CHANGE_STATE: state 1 while the character is away on an
/// expedition / the Domination server (0 = at home) and the time of the last transfer (cooldown =
/// SERVER_CHANGE_CONDITION
/// delay).
/// </summary>
[Packet(PacketType.ClientGameServerChangeState)]
public sealed class ServerChangeStateHandler(ProfileService profiles, WorldRegistry worlds)
    : PacketHandler<CLIENT_GAME_SERVER_CHANGE_STATE>
{
    private const int AtHome = 0;
    private const int Away = 1;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_SERVER_CHANGE_STATE req)
    {
        var characterId = ctx.Session.CharacterId ?? 0;

        long lastChangeAt = 0;
        if (characterId != 0)
        {
            var profile = await profiles.FindAsync(characterId);
            lastChangeAt = profile?.LastServerChangeAt ?? 0;
        }

        var reply = new GAME_CLIENT_SERVER_CHANGE_STATE
        {
            State = worlds.VisitOf(characterId) is not null ? Away : AtHome,
            PrevChangeTimeSec = lastChangeAt,
        };
        await ctx.SendAsync(PacketType.GameClientServerChangeState, reply);
    }
}
