using Mistgate.Game.Growth;
using Mistgate.Game.Rewards;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.ClosedTraining;

/// <summary>
/// CLIENT_GAME_CLOSED_TRAINING_UPGRADE {StatusId} -> pays CLOSED_TRAINING_LEVEL cost, rolls success/fail/critical
/// -> GAME_CLIENT_CLOSED_TRAINING_UPGRADE.
/// </summary>
[Packet(PacketType.ClientGameClosedTrainingUpgrade)]
public sealed class ClosedTrainingUpgradeHandler(ClosedTrainingService closed, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_CLOSED_TRAINING_UPGRADE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CLOSED_TRAINING_UPGRADE req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var (result, level, step, bag) = await closed.UpgradeAsync(characterId, req.StatusId);

        var reply = new GAME_CLIENT_CLOSED_TRAINING_UPGRADE
        {
            Result = result,
            StatusId = req.StatusId,
            ResultLevel = level,
            ResultCollectstep = step,
            InternalInjuryResistance = ClosedTrainingService.Resistance(step),
            CostInfo = bag.FirstCost,
        };
        reply.UpdateItems.AddRange(bag.StackViews);

        await ctx.SendAsync(PacketType.GameClientClosedTrainingUpgrade, reply);

        if (bag.Costs.Count > 1)
        {
            await RewardPush.SendAsync(ctx, bag, items: false, stacks: false);
        }

        if (ctx.Session.CharacterId is { } statsCharacterId)
        {
            await stats.PushAsync(ctx, statsCharacterId);
        }
    }
}
