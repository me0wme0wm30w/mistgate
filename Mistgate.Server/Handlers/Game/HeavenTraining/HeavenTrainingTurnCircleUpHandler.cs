using Mistgate.Game.Growth;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.HeavenTraining;

/// <summary>
/// CLIENT_GAME_HEAVEN_TRAINING_TURN_CIRCLE_UP {GroupId} -> pays HEAVEN_TRAINING_GRADE cost, starts the upgrade timer ->
/// GAME_CLIENT_HEAVEN_TRAINING_TURN_CIRCLE_UP.
/// </summary>
[Packet(PacketType.ClientGameHeavenTrainingTurnCircleUp)]
public sealed class HeavenTrainingTurnCircleUpHandler(HeavenTrainingService heaven, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_HEAVEN_TRAINING_TURN_CIRCLE_UP>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_HEAVEN_TRAINING_TURN_CIRCLE_UP req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var (result, expireTime, bag) = await heaven.TurnCircleUpAsync(characterId, req.GroupId);

        var reply = new GAME_CLIENT_HEAVEN_TRAINING_TURN_CIRCLE_UP { Result = result, UpgradeExpireTime = expireTime };
        reply.CostInfos.AddRange(bag.CostInfos);
        reply.DelItemList.AddRange(bag.StackViews);
        await ctx.SendAsync(PacketType.GameClientHeavenTrainingTurnCircleUp, reply);

        if (ctx.Session.CharacterId is { } currentCharacterId)
        {
            await stats.PushAsync(ctx, currentCharacterId);
        }
    }
}
