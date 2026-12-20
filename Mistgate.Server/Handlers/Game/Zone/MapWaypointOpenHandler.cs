using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Zone;

/// <summary>
/// CLIENT_GAME_MAP_WAYPOINT_OPEN {waypoint_id} -> GAME_CLIENT_MAP_WAYPOINT_OPEN: unlock a waypoint of the current stage
/// (WAYPOINT table).
/// </summary>
[Packet(PacketType.ClientGameMapWaypointOpen)]
public sealed class MapWaypointOpenHandler(ProgressService progress, CharacterService characters)
    : PacketHandler<_packet_c_map_waypoint_open>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_map_waypoint_open req)
    {
        var reply = new _packet_s_map_waypoint_open { WaypointId = req.WaypointId };
        var waypoint = progress.Waypoint(req.WaypointId);

        if (ctx.Session.CharacterId is not { } characterId
            || await characters.FindAsync(characterId) is not { } character)
        {
            reply.Result = (int)PacketError.CommonNotExistsCharacter;
        }
        else if (waypoint is null)
        {
            reply.Result = (int)PacketError.MapWaypointNotExistTableMapWaypoint;
        }
        else if (waypoint.Int("StageId") is > 0 and var stage && stage != character.Location.StageId)
        {
            reply.Result = (int)PacketError.MapWaypointNotCurrentStage;
        }
        else
        {
            await progress.OpenWaypointAsync(characterId, req.WaypointId);
        }

        await ctx.SendAsync(PacketType.GameClientMapWaypointOpen, reply);
    }
}
