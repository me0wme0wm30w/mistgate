using Mistgate.Game.Growth;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.HeavenTraining;

/// <summary>
/// CLIENT_GAME_HEAVEN_TRAINING_TURN_CIRCLE_UP_COMPLETE {GroupId} -> finished timer raises the grade and adds random
/// options -> GAME_CLIENT_HEAVEN_TRAINING_TURN_CIRCLE_UP_COMPLETE.
/// </summary>
[Packet(PacketType.ClientGameHeavenTrainingTurnCircleUpComplete)]
public sealed class HeavenTrainingTurnCircleUpCompleteHandler(HeavenTrainingService heaven, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_HEAVEN_TRAINING_TURN_CIRCLE_UP_COMPLETE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_HEAVEN_TRAINING_TURN_CIRCLE_UP_COMPLETE req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var (result, options) = await heaven.CompleteCircleUpAsync(characterId, req.GroupId);

        var reply = new GAME_CLIENT_HEAVEN_TRAINING_TURN_CIRCLE_UP_COMPLETE { Result = result, GroupId = req.GroupId };
        reply.RandomOptionList.AddRange(options);
        await ctx.SendAsync(PacketType.GameClientHeavenTrainingTurnCircleUpComplete, reply);

        if (ctx.Session.CharacterId is { } currentCharacterId)
        {
            await stats.PushAsync(ctx, currentCharacterId);
        }
    }
}
