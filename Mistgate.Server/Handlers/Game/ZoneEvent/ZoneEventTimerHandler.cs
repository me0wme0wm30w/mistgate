using Mistgate.Game;
using Mistgate.Game.Instances;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.ZoneEvent;

/// <summary>
/// CLIENT_GAME_ZONE_EVENT_TIMER -> GAME_CLIENT_ZONE_EVENT_TIMER: remaining time of the current timed stay (secret peak
/// / magic
/// square / dead valley), 0 otherwise.
/// </summary>
[Packet(PacketType.ClientGameZoneEventTimer)]
public sealed class ZoneEventTimerHandler(DungeonService dungeons) : PacketHandler<CLIENT_GAME_ZONE_EVENT_TIMER>
{
    private static readonly int[] TimedContents =
    [
        DungeonService.Secret,
        DungeonService.MagicSquare,
        DungeonService.BlackDragon,
        DungeonService.DeadValley,
    ];

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_ZONE_EVENT_TIMER req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        long remaining = 0;
        var timerIndex = 0;

        foreach (var content in TimedContents)
        {
            var stay = await dungeons.StayAsync(characterId, content);
            if (stay is null || stay.Value == 0 || stay.Time == 0) continue;

            remaining = Math.Max(0, stay.Time - UnixTime.Now);
            timerIndex = content;
            break;
        }

        var reply = new GAME_CLIENT_ZONE_EVENT_TIMER { TimerIndex = timerIndex, RemainingTime = remaining };
        await ctx.SendAsync(PacketType.GameClientZoneEventTimer, reply);
    }
}
