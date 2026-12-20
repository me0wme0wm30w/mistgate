using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Login;

/// <summary>CLIENT_GAME_CHARACTER_MAP_WAYPOINT_DATA -> unlocked map waypoints.</summary>
[Packet(PacketType.ClientGameCharacterMapWaypointData)]
public sealed class CharacterMapWaypointDataHandler(ProgressService progress)
    : PacketHandler<_packet_c_map_waypoint_data>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_map_waypoint_data req)
    {
        var reply = new _packet_s_map_waypoint_data();

        if (ctx.Session.CharacterId is { } characterId)
        {
            reply.MapWaypointIdList.AddRange(await progress.WaypointsAsync(characterId));
        }

        await ctx.SendAsync(PacketType.GameClientCharacterMapWaypointData, reply);
    }
}
