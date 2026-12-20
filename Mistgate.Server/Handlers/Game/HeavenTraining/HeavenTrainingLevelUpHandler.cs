using Mistgate.Game.Growth;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.HeavenTraining;

/// <summary>
/// CLIENT_GAME_HEAVEN_TRAINING_LEVEL_UP {TableId} -> pays HEAVEN_TRAINING_LEVEL cost, rolls success/fail/critical ->
/// GAME_CLIENT_HEAVEN_TRAINING_LEVEL_UP.
/// </summary>
[Packet(PacketType.ClientGameHeavenTrainingLevelUp)]
public sealed class HeavenTrainingLevelUpHandler(HeavenTrainingService heaven, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_HEAVEN_TRAINING_LEVEL_UP>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_HEAVEN_TRAINING_LEVEL_UP req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var (result, fluctuation, node, level, bag) = await heaven.LevelUpAsync(characterId, req.TableId);

        var reply = new GAME_CLIENT_HEAVEN_TRAINING_LEVEL_UP
        {
            Result = result,
            ResultFluctuation = fluctuation,
            Node = node,
            Level = level,
        };
        reply.CostInfos.AddRange(bag.CostInfos);
        reply.DelItemList.AddRange(bag.StackViews);
        await ctx.SendAsync(PacketType.GameClientHeavenTrainingLevelUp, reply);

        if (ctx.Session.CharacterId is { } currentCharacterId)
        {
            await stats.PushAsync(ctx, currentCharacterId);
        }
    }
}
