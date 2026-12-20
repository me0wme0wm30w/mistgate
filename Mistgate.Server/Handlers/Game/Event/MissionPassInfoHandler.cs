using Mistgate.Game.Passes;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Event;

/// <summary>
/// CLIENT_GAME_MISSION_PASS_INFO {EventId} -> GAME_CLIENT_MISSION_PASS_INFO: claimed step per EVENT_MISSION_PASS_REWARD
/// group.
/// </summary>
[Packet(PacketType.ClientGameMissionPassInfo)]
public sealed class MissionPassInfoHandler(MissionPassService passes) : PacketHandler<CLIENT_GAME_MISSION_PASS_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_MISSION_PASS_INFO req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var reply = new GAME_CLIENT_MISSION_PASS_INFO { EventId = req.EventId };
        reply.MissionPassList.AddRange(await passes.MissionPassAsync(characterId, req.EventId));

        await ctx.SendAsync(PacketType.GameClientMissionPassInfo, reply);
    }
}
