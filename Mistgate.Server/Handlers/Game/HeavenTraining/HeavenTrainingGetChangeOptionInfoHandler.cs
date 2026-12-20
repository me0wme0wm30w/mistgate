using Mistgate.Game.Growth;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.HeavenTraining;

/// <summary>
/// CLIENT_GAME_HEAVEN_TRAINING_GET_CHANGE_OPTION_INFO {GroupId} -> GAME_CLIENT_HEAVEN_TRAINING_GET_CHANGE_OPTION_INFO:
/// pending (undecided) option roll.
/// </summary>
[Packet(PacketType.ClientGameHeavenTrainingGetChangeOptionInfo)]
public sealed class HeavenTrainingGetChangeOptionInfoHandler(HeavenTrainingService heaven)
    : PacketHandler<CLIENT_GAME_HEAVEN_TRAINING_GET_CHANGE_OPTION_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_HEAVEN_TRAINING_GET_CHANGE_OPTION_INFO req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var (group, options) = await heaven.UndecidedAsync(characterId, req.GroupId);

        var reply = new GAME_CLIENT_HEAVEN_TRAINING_GET_CHANGE_OPTION_INFO { UndecidedGroupId = group };
        reply.UndecidedRandomOptionList.AddRange(options);
        await ctx.SendAsync(PacketType.GameClientHeavenTrainingGetChangeOptionInfo, reply);
    }
}
