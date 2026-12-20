using Mistgate.Game.Growth;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.HeavenTraining;

/// <summary>
/// CLIENT_GAME_HEAVEN_TRAINING_INFO -> GAME_CLIENT_HEAVEN_TRAINING_INFO: node levels and grade state per group.
/// </summary>
[Packet(PacketType.ClientGameHeavenTrainingInfo)]
public sealed class HeavenTrainingInfoHandler(HeavenTrainingService heaven)
    : PacketHandler<CLIENT_GAME_HEAVEN_TRAINING_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_HEAVEN_TRAINING_INFO req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var (nodes, grades) = await heaven.InfoAsync(characterId);

        var reply = new GAME_CLIENT_HEAVEN_TRAINING_INFO { Result = true };
        reply.NodeInfo.AddRange(nodes);
        reply.GradeInfo.AddRange(grades);
        await ctx.SendAsync(PacketType.GameClientHeavenTrainingInfo, reply);
    }
}
