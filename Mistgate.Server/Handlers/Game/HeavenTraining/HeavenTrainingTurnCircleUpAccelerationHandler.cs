using Mistgate.Game.Growth;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.HeavenTraining;

/// <summary>
/// CLIENT_GAME_HEAVEN_TRAINING_TURN_CIRCLE_UP_ACCELERATION {GroupId, PointValue} -> shortens the upgrade timer by
/// PointValue seconds (0 = finish) -> GAME_CLIENT_HEAVEN_TRAINING_TURN_CIRCLE_UP_ACCELERATION.
/// </summary>
[Packet(PacketType.ClientGameHeavenTrainingTurnCircleUpAcceleration)]
public sealed class HeavenTrainingTurnCircleUpAccelerationHandler(
    HeavenTrainingService heaven,
    CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_HEAVEN_TRAINING_TURN_CIRCLE_UP_ACCELERATION>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_HEAVEN_TRAINING_TURN_CIRCLE_UP_ACCELERATION req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var (result, grade) = await heaven.AccelerateAsync(characterId, req.GroupId, slump: false, req.PointValue);

        await ctx.SendAsync(
            PacketType.GameClientHeavenTrainingTurnCircleUpAcceleration,
            new GAME_CLIENT_HEAVEN_TRAINING_TURN_CIRCLE_UP_ACCELERATION { Result = result });

        if (result == 0)
        {
            var update = new GAME_CLIENT_HEAVEN_TRAINING_TURN_CIRCLE_UP_TIME_UPDATE
            {
                GroupId = req.GroupId,
                ExpireTime = (int)grade.Time,
            };
            await ctx.SendAsync(PacketType.GameClientHeavenTrainingTurnCircleUpTimeUpdate, update);
        }

        if (ctx.Session.CharacterId is { } currentCharacterId)
        {
            await stats.PushAsync(ctx, currentCharacterId);
        }
    }
}
