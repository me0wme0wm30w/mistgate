using Mistgate.Game.CompetitiveRaids;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Zone;

/// <summary>
/// CLIENT_GAME_REQ_COMPETE_RESULT_INFO -> GAME_CLIENT_ACK_COMPETE_RESULT_INFO with the caller's result of its Competitive
/// Raid (<see cref="CompeteRaidResults"/>) once the raid is decided. Outside a raid the request fails
/// (COMPETE_DUNGEON_ERROR_NOT_COMPETE_DUNGEON_MAP); before the result it fails with the notice
/// COMMON_TRY_AGAIN_IN_A_FEW_MINUTES ("Cannot be used right now").
/// </summary>
[Packet(PacketType.ClientGameReqCompeteResultInfo)]
public sealed class ReqCompeteResultInfoHandler(CompeteRaidRegistry raids) : PacketHandler<CLIENT_GAME_REQ_COMPETE_RESULT_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_REQ_COMPETE_RESULT_INFO req)
    {
        var reply = new GAME_CLIENT_ACK_COMPETE_RESULT_INFO();

        if (ctx.Session.CharacterId is not { } characterId)
        {
            reply.Result = (uint)PacketError.CommonNotExistsCharacter;
        }
        else if (raids.Of(characterId) is not { } raid)
        {
            reply.Result = (uint)PacketError.CompeteDungeonErrorNotCompeteDungeonMap;
        }
        else if (CompeteRaidFlowService.ResultOf(raid, characterId) is { } info)
        {
            reply.CommonInfo = info;
        }
        else
        {
            reply.Result = (uint)PacketError.CommonTryAgainInAFewMinutes;
        }

        await ctx.SendAsync(PacketType.GameClientAckCompeteResultInfo, reply);
    }
}
