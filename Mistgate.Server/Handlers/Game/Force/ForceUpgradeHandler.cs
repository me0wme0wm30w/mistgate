using Mistgate.Game.Force;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Force;

/// <summary>
/// CLIENT_GAME_FORCE_UPGRADE -> GAME_CLIENT_FORCE_UPGRADE: hard training of a force panel
/// (CHARACTER_FORCE_LEVEL costs).
/// </summary>
[Packet(PacketType.ClientGameForceUpgrade)]
public sealed class ForceUpgradeHandler(ForceService forces, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_FORCE_UPGRADE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_FORCE_UPGRADE req)
    {
        var outcome = ctx.Session.CharacterId is { } characterId
            ? await forces.UpgradeAsync(characterId, req.ForceId)
            : new ForceOutcome((int)PacketError.CommonNotExistsCharacter, null, [], []);

        var reply = new GAME_CLIENT_FORCE_UPGRADE
        {
            Result = outcome.Error,
            Data = outcome.Force is { } force ? ForceService.View(force) : new _force_info { ForceId = req.ForceId },
        };
        reply.DelItemList.AddRange(outcome.Deleted);
        reply.CostInfo.AddRange(outcome.Costs);

        await ctx.SendAsync(PacketType.GameClientForceUpgrade, reply);
        await PushStatsAsync(ctx);
    }

    private async Task PushStatsAsync(PacketContext ctx)
    {
        if (ctx.Session.CharacterId is { } characterId)
        {
            await stats.PushAsync(ctx, characterId);
        }
    }
}
