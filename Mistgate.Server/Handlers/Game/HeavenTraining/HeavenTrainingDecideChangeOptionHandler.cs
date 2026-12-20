using Mistgate.Game.Growth;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.HeavenTraining;

/// <summary>
/// CLIENT_GAME_HEAVEN_TRAINING_DECIDE_CHANGE_OPTION {GroupId, IsNewOption} -> keeps or applies the undecided roll ->
/// GAME_CLIENT_HEAVEN_TRAINING_DECIDE_CHANGE_OPTION.
/// </summary>
[Packet(PacketType.ClientGameHeavenTrainingDecideChangeOption)]
public sealed class HeavenTrainingDecideChangeOptionHandler(HeavenTrainingService heaven, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_HEAVEN_TRAINING_DECIDE_CHANGE_OPTION>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_HEAVEN_TRAINING_DECIDE_CHANGE_OPTION req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var (result, options) = await heaven.DecideAsync(characterId, req.GroupId, req.IsNewOption);

        var reply = new GAME_CLIENT_HEAVEN_TRAINING_DECIDE_CHANGE_OPTION
        {
            Result = (uint)result,
            GroupId = req.GroupId,
        };
        reply.RandomOptionList.AddRange(options);
        await ctx.SendAsync(PacketType.GameClientHeavenTrainingDecideChangeOption, reply);

        if (ctx.Session.CharacterId is { } currentCharacterId)
        {
            await stats.PushAsync(ctx, currentCharacterId);
        }
    }
}
