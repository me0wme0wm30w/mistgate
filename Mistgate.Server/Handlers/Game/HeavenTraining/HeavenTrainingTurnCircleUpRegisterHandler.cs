using Mistgate.Game.Growth;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.HeavenTraining;

/// <summary>
/// CLIENT_GAME_HEAVEN_TRAINING_TURN_CIRCLE_UP_REGISTER {GroupId} (no own reply) -> guild-help shortens the upgrade timer
/// -> GAME_CLIENT_HEAVEN_TRAINING_TURN_CIRCLE_UP_TIME_UPDATE.
/// </summary>
[Packet(PacketType.ClientGameHeavenTrainingTurnCircleUpRegister)]
public sealed class HeavenTrainingTurnCircleUpRegisterHandler(HeavenTrainingService heaven, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_HEAVEN_TRAINING_TURN_CIRCLE_UP_REGISTER>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_HEAVEN_TRAINING_TURN_CIRCLE_UP_REGISTER req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var grade = await heaven.RegisterHelpAsync(characterId, req.GroupId, slump: false);

        var update = new GAME_CLIENT_HEAVEN_TRAINING_TURN_CIRCLE_UP_TIME_UPDATE
        {
            GroupId = req.GroupId,
            ExpireTime = (int)grade.Time,
        };
        await ctx.SendAsync(PacketType.GameClientHeavenTrainingTurnCircleUpTimeUpdate, update);

        if (ctx.Session.CharacterId is { } currentCharacterId)
        {
            await stats.PushAsync(ctx, currentCharacterId);
        }
    }
}
