using Mistgate.Game.Passes;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Event;

/// <summary>
/// CLIENT_GAME_MISSION_DATA_INFO {EventId} -> GAME_CLIENT_MISSION_DATA_INFO: mission pass condition counters.
/// </summary>
[Packet(PacketType.ClientGameMissionDataInfo)]
public sealed class MissionDataInfoHandler(MissionPassService passes) : PacketHandler<CLIENT_GAME_MISSION_DATA_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_MISSION_DATA_INFO req)
    {
        var reply = new GAME_CLIENT_MISSION_DATA_INFO();
        reply.MissionDataList.AddRange(passes.MissionData(req.EventId));

        await ctx.SendAsync(PacketType.GameClientMissionDataInfo, reply);
    }
}
