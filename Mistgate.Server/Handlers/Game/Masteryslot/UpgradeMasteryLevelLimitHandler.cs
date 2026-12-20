using Mistgate.Game.Growth;
using Mistgate.Game.Items;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Masteryslot;

/// <summary>
/// CLIENT_GAME_UPGRADE_MASTERY_LEVEL_LIMIT: next CHARACTER_MASTERY_LEVEL_LIMIT step (CapNeedLevel, CapMaterial*,
/// CapStepCost*) -> GAME_CLIENT_UPGRADE_MASTERY_LEVEL_LIMIT.
/// </summary>
[Packet(PacketType.ClientGameUpgradeMasteryLevelLimit)]
public sealed class UpgradeMasteryLevelLimitHandler(MasteryService mastery, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_UPGRADE_MASTERY_LEVEL_LIMIT>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_UPGRADE_MASTERY_LEVEL_LIMIT req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var changes = new ItemChanges();

        int result = await mastery.RaiseLimitAsync(characterId, changes);
        if (result == ItemOpsService.Ok)
        {
            await mastery.SaveAsync();
        }

        var reply = new GAME_CLIENT_UPGRADE_MASTERY_LEVEL_LIMIT
        {
            Result = (uint)result,
            LevelLimitGrade = (uint)await mastery.LimitGradeAsync(characterId),
            CostInfo = changes.Costs.FirstOrDefault(),
        };
        reply.UpdateItems.AddRange(changes.Stacks);
        await ctx.SendAsync(PacketType.GameClientUpgradeMasteryLevelLimit, reply);

        await stats.PushAsync(ctx, ctx.Session.CharacterId ?? 0);
    }
}
