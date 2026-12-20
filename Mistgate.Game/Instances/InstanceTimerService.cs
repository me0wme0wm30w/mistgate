using Microsoft.Extensions.Logging;
using Mistgate.Game.Characters;
using Mistgate.Game.DeadValley;
using Mistgate.Game.Warp;
using Mistgate.Game.World;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Game.Instances;

/// <summary>
/// Dungeon clocks: GAME_CLIENT_START_TIMER on arrival in an instance (time limit, or the exit countdown after a clear; plus
/// WORLD_CLIENT_NOTIFY_PARTY_DUNGEON_START for parties). Shared timed dungeons (secret peak, magic square, black dragon,
/// dead valley) stay shared stage zones like on the official servers; their stay exit time is enforced here
/// (<see cref="WatchStayAsync"/>, <see cref="ExpireStayAsync"/>). Logs under the InstanceService category.
/// </summary>
public sealed class InstanceTimerService(
    InstanceRegistry instances,
    WarpService warps,
    DungeonService dungeons,
    CharacterService characters,
    CharacterContextService contexts,
    DeadValleyService deadValley,
    ILogger<InstanceTimerService> log)
{
    /// <summary>START_TIMER timer_index of the dungeon time limit / of the exit countdown after a clear (INSTANCE_DUNGEON_SETTING Timer1 / Timer3).</summary>
    public const int TimerLimit = 1, TimerExit = 3;

    private static readonly int[] TimedStayContents =
    [
        DungeonService.Secret,
        DungeonService.MagicSquare,
        DungeonService.BlackDragon,
        DungeonService.DeadValley,
    ];

    public static Task SendTimerAsync(PacketContext ctx, int index, long seconds)
    {
        var timer = new _packet_s_start_timer
        {
            RemainingTime = Math.Max(0, seconds) * 1000,
            TimerIndex = index,
        };

        return ctx.SendAsync(PacketType.GameClientStartTimer, timer);
    }

    /// <summary>
    /// After END_LOADING put the player into a zone: instance timers (a contest's own, <see cref="IInstanceContest"/>), shared
    /// timed dungeon stays.
    /// </summary>
    public async Task OnEnteredAsync(PacketContext ctx, PlayerEntity player, Zone zone)
    {
        var instance = instances.ForZone(zone.Uid);
        if (instance is null)
        {
            await WatchStayAsync(player.CharacterId, zone.StageId);
            return;
        }

        // a contest (Arena match, Competitive Raid) sends its own phase timers
        if (instance.Contest is { } contest)
        {
            await contest.OnEnteredAsync(ctx, player, instance);
            return;
        }

        var now = UnixTime.Now;
        if (instance.Cleared && instance.ExitAt > now)
        {
            await SendTimerAsync(ctx, TimerExit, instance.ExitAt - now);
        }
        else if (!instance.Cleared)
        {
            await SendTimerAsync(ctx, TimerLimit, instance.EndsAt - now);
        }

        if (instance.PartyUid != 0)
        {
            var partyStart = new WORLD_CLIENT_NOTIFY_PARTY_DUNGEON_START { DungeonStartTime = (uint)instance.StartedAt };
            await ctx.SendAsync(PacketType.WorldClientNotifyPartyDungeonStart, partyStart);
        }
    }

    /// <summary>Arm the exit timer of the character's running timed-dungeon stay (if it is in a non-field stage).</summary>
    public async Task WatchStayAsync(long characterId, int stageId)
    {
        if (!warps.IsInstance(stageId))
        {
            instances.UnwatchStay(characterId);
            return;
        }

        foreach (var content in TimedStayContents)
        {
            var stay = await dungeons.StayAsync(characterId, content);
            if (stay is { Value: not 0, Time: > 0 })
            {
                instances.WatchStay(characterId, content, stay.Time);
                return;
            }
        }
    }

    /// <summary>A timed stay ran out: end it and send the player back (only when it is still inside a dungeon stage).</summary>
    public async Task ExpireStayAsync(PlayerEntity player, int content)
    {
        var stay = await dungeons.StayAsync(player.CharacterId, content);
        if (stay is null || stay.Value == 0)
        {
            return;
        }

        // The stay was extended meanwhile: watch the new exit time instead.
        if (stay.Time > UnixTime.Now)
        {
            instances.WatchStay(player.CharacterId, content, stay.Time);
            return;
        }

        // the end of a Dead Valley battle: its ranking, rewards and result screen
        if (content == DungeonService.DeadValley)
        {
            await deadValley.FinishBattleAsync(player.CharacterId);
        }

        var (_, stage) = await dungeons.LeaveAsync(player.CharacterId, content);

        var character = await characters.FindAsync(player.CharacterId);
        if (character is null || !warps.IsInstance(character.Location.StageId))
        {
            return;
        }

        var ctx = contexts.For(null, player.CharacterId, log);
        if (ctx is null)
        {
            return;
        }

        var returnStage = stage > 0 ? stage : character.Location.StageId;
        var result = await warps.WarpAsync(ctx, warps.Return(returnStage, character.ClassId));

        log.LogInformation("dungeon stay {Content}: time over for {Name} -> back ({Result})", content, character.Name, result);
    }
}
