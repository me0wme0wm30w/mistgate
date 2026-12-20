using Mistgate.Game.Growth;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.HeavenTraining;

/// <summary>
/// CLIENT_GAME_HEAVEN_TRAINING_CHANGE_OPTION {GroupId} -> pays the change cost, rolls undecided options ->
/// GAME_CLIENT_HEAVEN_TRAINING_CHANGE_OPTION.
/// </summary>
[Packet(PacketType.ClientGameHeavenTrainingChangeOption)]
public sealed class HeavenTrainingChangeOptionHandler(HeavenTrainingService heaven, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_HEAVEN_TRAINING_CHANGE_OPTION>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_HEAVEN_TRAINING_CHANGE_OPTION req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var (result, bag, undecided) = await heaven.ChangeOptionAsync(characterId, req.GroupId);

        var reply = new GAME_CLIENT_HEAVEN_TRAINING_CHANGE_OPTION { Result = result };
        reply.CostList.AddRange(bag.CostInfos);
        reply.DelItemList.AddRange(bag.StackViews);
        reply.UndecidedRandomOptionList.AddRange(undecided);
        await ctx.SendAsync(PacketType.GameClientHeavenTrainingChangeOption, reply);

        if (ctx.Session.CharacterId is { } currentCharacterId)
        {
            await stats.PushAsync(ctx, currentCharacterId);
        }
    }
}
