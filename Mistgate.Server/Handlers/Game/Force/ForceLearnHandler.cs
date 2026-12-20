using Mistgate.Game.Force;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Force;

/// <summary>
/// CLIENT_GAME_FORCE_LEARN -> GAME_CLIENT_FORCE_LEARN: open a force panel (consumes CHARACTER_FORCE open items).
/// </summary>
[Packet(PacketType.ClientGameForceLearn)]
public sealed class ForceLearnHandler(ForceService forces, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_FORCE_LEARN>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_FORCE_LEARN req)
    {
        var outcome = ctx.Session.CharacterId is { } characterId
            ? await forces.LearnAsync(characterId, req.ForceId)
            : new ForceOutcome((int)PacketError.CommonNotExistsCharacter, null, [], []);

        var reply = new GAME_CLIENT_FORCE_LEARN
        {
            Result = outcome.Error,
            Data = outcome.Force is { } force ? ForceService.View(force) : new _force_info { ForceId = req.ForceId },
        };
        reply.DelItemList.AddRange(outcome.Deleted);

        await ctx.SendAsync(PacketType.GameClientForceLearn, reply);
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
