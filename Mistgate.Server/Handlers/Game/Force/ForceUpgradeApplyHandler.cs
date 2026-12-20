using Mistgate.Game.Force;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Force;

/// <summary>
/// CLIENT_GAME_FORCE_UPGRADE_APPLY -> GAME_CLIENT_FORCE_UPGRADE_APPLY: finish a running hard training (pass items when
/// early).
/// </summary>
[Packet(PacketType.ClientGameForceUpgradeApply)]
public sealed class ForceUpgradeApplyHandler(ForceService forces, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_FORCE_UPGRADE_APPLY>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_FORCE_UPGRADE_APPLY req)
    {
        var outcome = ctx.Session.CharacterId is { } characterId
            ? await forces.ApplyAsync(characterId, req.ForceId)
            : new ForceOutcome((int)PacketError.CommonNotExistsCharacter, null, [], []);

        var reply = new GAME_CLIENT_FORCE_UPGRADE_APPLY
        {
            Result = outcome.Error,
            Data = outcome.Force is { } force ? ForceService.View(force) : new _force_info { ForceId = req.ForceId },
        };
        reply.DelItemList.AddRange(outcome.Deleted);

        await ctx.SendAsync(PacketType.GameClientForceUpgradeApply, reply);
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
