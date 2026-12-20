using Mistgate.Game;
using Mistgate.Game.Growth;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.HeavenTraining;

/// <summary>
/// CLIENT_GAME_HEAVEN_TRAINING_SLUMP_ACCELERATION {GroupId, PointValue} -> shortens the slump by PointValue seconds
/// (0 = end) -> GAME_CLIENT_HEAVEN_TRAINING_SLUMP_ACCELERATION.
/// </summary>
[Packet(PacketType.ClientGameHeavenTrainingSlumpAcceleration)]
public sealed class HeavenTrainingSlumpAccelerationHandler(HeavenTrainingService heaven, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_HEAVEN_TRAINING_SLUMP_ACCELERATION>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_HEAVEN_TRAINING_SLUMP_ACCELERATION req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var (result, grade) = await heaven.AccelerateAsync(characterId, req.GroupId, slump: true, req.PointValue);

        await ctx.SendAsync(
            PacketType.GameClientHeavenTrainingSlumpAcceleration,
            new GAME_CLIENT_HEAVEN_TRAINING_SLUMP_ACCELERATION { Result = result });

        if (result == 0)
        {
            var update = new GAME_CLIENT_HEAVEN_TRAINING_SLUMP_TIME_UPDATE
            {
                GroupId = req.GroupId,
                RemainTime = (int)Math.Max(0, grade.Value2 - UnixTime.Now),
            };
            await ctx.SendAsync(PacketType.GameClientHeavenTrainingSlumpTimeUpdate, update);
        }

        if (ctx.Session.CharacterId is { } currentCharacterId)
        {
            await stats.PushAsync(ctx, currentCharacterId);
        }
    }
}
