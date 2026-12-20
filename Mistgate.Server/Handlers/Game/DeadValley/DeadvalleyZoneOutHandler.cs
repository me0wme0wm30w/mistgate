using Mistgate.Game;
using Mistgate.Game.DeadValley;
using Mistgate.Game.Instances;
using Mistgate.Game.Rewards;
using Mistgate.Game.Warp;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.DeadValley;

/// <summary>
/// CLIENT_GAME_DEADVALLEY_ZONE_OUT (no reply) -> ends the stay and warps back, after GAME_CLIENT_DEADVALLEY_STATE. Leaving
/// while the battle time runs forfeits the battle (no score, no reward); once it is over the battle is scored and
/// rewarded (DeadValleyService.FinishBattleAsync).
/// </summary>
[Packet(PacketType.ClientGameDeadvalleyZoneOut)]
public sealed class DeadvalleyZoneOutHandler(
    DeadValleyService valley,
    DungeonService dungeons,
    WarpService warps,
    RewardService rewards)
    : PacketHandler<CLIENT_GAME_DEADVALLEY_ZONE_OUT>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_DEADVALLEY_ZONE_OUT req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        var stay = await dungeons.StayAsync(characterId, DungeonService.DeadValley);
        if (stay is not { Value: not 0 })
        {
            return;
        }

        if (stay.Time > UnixTime.Now)
        {
            await valley.ForfeitBattleAsync(characterId);
        }
        else
        {
            await valley.FinishBattleAsync(characterId);
        }

        var (_, stage) = await dungeons.LeaveAsync(characterId, DungeonService.DeadValley);

        await ctx.SendAsync(PacketType.GameClientDeadvalleyState, new GAME_CLIENT_DEADVALLEY_STATE { State = 0 });

        await warps.WarpAsync(ctx, warps.Return(stage, await rewards.ClassIdAsync(characterId)));
    }
}
