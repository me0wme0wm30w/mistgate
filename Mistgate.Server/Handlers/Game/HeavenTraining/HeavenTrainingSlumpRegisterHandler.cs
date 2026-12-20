using Mistgate.Game;
using Mistgate.Game.Growth;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.HeavenTraining;

/// <summary>
/// CLIENT_GAME_HEAVEN_TRAINING_SLUMP_REGISTER {GroupId} (no own reply) -> guild-help shortens the slump ->
/// GAME_CLIENT_HEAVEN_TRAINING_SLUMP_TIME_UPDATE.
/// </summary>
[Packet(PacketType.ClientGameHeavenTrainingSlumpRegister)]
public sealed class HeavenTrainingSlumpRegisterHandler(HeavenTrainingService heaven, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_HEAVEN_TRAINING_SLUMP_REGISTER>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_HEAVEN_TRAINING_SLUMP_REGISTER req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var grade = await heaven.RegisterHelpAsync(characterId, req.GroupId, slump: true);

        var update = new GAME_CLIENT_HEAVEN_TRAINING_SLUMP_TIME_UPDATE
        {
            GroupId = req.GroupId,
            RemainTime = (int)Math.Max(0, grade.Value2 - UnixTime.Now),
        };
        await ctx.SendAsync(PacketType.GameClientHeavenTrainingSlumpTimeUpdate, update);

        if (ctx.Session.CharacterId is { } currentCharacterId)
        {
            await stats.PushAsync(ctx, currentCharacterId);
        }
    }
}
