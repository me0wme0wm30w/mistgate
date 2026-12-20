using Mistgate.Game.Growth;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.ClosedTraining;

/// <summary>
/// CLIENT_GAME_CLOSED_TRAINING_INFO -> GAME_CLIENT_CLOSED_TRAINING_INFO: CLOSED_TRAINING_STATUS slots of the class with
/// own levels, total level and collect step.
/// </summary>
[Packet(PacketType.ClientGameClosedTrainingInfo)]
public sealed class ClosedTrainingInfoHandler(ClosedTrainingService closed)
    : PacketHandler<CLIENT_GAME_CLOSED_TRAINING_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CLOSED_TRAINING_INFO req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var info = await closed.InfoAsync(characterId);

        await ctx.SendAsync(PacketType.GameClientClosedTrainingInfo, info);
    }
}
