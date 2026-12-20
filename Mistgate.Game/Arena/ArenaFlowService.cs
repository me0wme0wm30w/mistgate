using Microsoft.Extensions.Logging;
using Google.Protobuf;
using Mistgate.Game.Characters;
using Mistgate.Game.Combat;
using Mistgate.Game.Instances;
using Mistgate.Game.Warp;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Game.Arena;

/// <summary>
/// The phases of an Arena match. A round starts with the wait (START_TIMER 1 "Wait Time", every fighter back on its feet
/// with full HP on its team's waiting spot), then the fight (START_TIMER 2 "Combat Time", every fighter on its team's
/// start spot). The fight is over when a team has nobody standing (a fighter who fell, left or is not inside does not
/// stand), or when the combat time runs out: then the team with more fighters standing takes the round (equal: a drawn
/// round). Each round ends with GAME_CLIENT_NTF_BATTLE_FIELD_ROUND_RESULT; the next round's wait is the break before
/// the next battle. Once the match is decided the closing countdown runs (START_TIMER 4) and the instance sends
/// everyone back when it is over; the record and counters are kept by <see cref="ArenaRecordService"/>.
/// GAME_CLIENT_NTF_BATTLE_USER_ALIVE_COUNT follows every change of the standing counts.
/// </summary>
public sealed class ArenaFlowService(
    ArenaMatchRegistry matches,
    InstanceRegistry instances,
    CharacterContextService contexts,
    PlayerRevivalService revival,
    WarpService warps,
    ArenaRecordService records,
    ILogger<ArenaFlowService> log)
{
    public const int WaitTimer = 1, FightTimer = 2, ClosingTimer = 4;

    /// <summary>One phase step of the match at <paramref name="now"/> (unix seconds).</summary>
    public async Task StepAsync(ArenaMatch match, long now)
    {
        await match.Gate.WaitAsync();
        try
        {
            await StepLockedAsync(match, now);
        }
        finally
        {
            match.Gate.Release();
        }
    }

    /// <summary>A fighter fell: the standing counts change and the round may be over.</summary>
    public async Task OnFallenAsync(ArenaMatch match, long now)
    {
        await match.Gate.WaitAsync();
        try
        {
            if (instances.Find(match.Uid) is not { } instance)
            {
                return;
            }

            await SendAliveCountAsync(match, instance);
            await SettleRoundAsync(match, instance, now);
        }
        finally
        {
            match.Gate.Release();
        }
    }

    /// <summary>A fighter arrived in the match: the running phase's timer and the standing counts.</summary>
    public async Task ShowAsync(PacketContext ctx, ArenaMatch match)
    {
        int index;
        long left;
        GAME_CLIENT_NTF_BATTLE_USER_ALIVE_COUNT alive;
        var present = Present(match);

        lock (match)
        {
            index = TimerOf(match.Phase);
            left = match.PhaseEndsAt - UnixTime.Now;
            alive = ArenaPackets.AliveCount(match, present);
        }

        await InstanceTimerService.SendTimerAsync(ctx, index, left);
        await ctx.SendAsync(PacketType.GameClientNtfBattleUserAliveCount, alive);
    }

    private async Task StepLockedAsync(ArenaMatch match, long now)
    {
        if (instances.Find(match.Uid) is not { } instance)
        {
            matches.Forget(match);
            return;
        }

        MarkLeavers(match);

        ArenaPhase phase;
        long endsAt;
        lock (match)
        {
            (phase, endsAt) = (match.Phase, match.PhaseEndsAt);
        }

        if (phase == ArenaPhase.Waiting && now >= endsAt)
        {
            await BeginFightAsync(match, instance, now);
        }
        else if (phase == ArenaPhase.Fighting)
        {
            await SettleRoundAsync(match, instance, now);
        }
        else if (phase == ArenaPhase.Closing && now >= endsAt)
        {
            matches.Forget(match);
        }
    }

    /// <summary>Fighters no longer assigned to the match's instance left it for good.</summary>
    private void MarkLeavers(ArenaMatch match)
    {
        var gone = new List<long>();
        lock (match)
        {
            foreach (var fighter in match.Fighters.Where(fighter => !fighter.Left))
            {
                if (instances.Of(fighter.CharacterId)?.Uid != match.Uid)
                {
                    fighter.Left = true;
                    gone.Add(fighter.CharacterId);
                }
            }
        }

        foreach (var characterId in gone)
        {
            matches.Release(match, characterId);
            log.LogInformation("arena {Uid}: {Character} left the match", match.Uid, characterId);
        }
    }

    private async Task BeginFightAsync(ArenaMatch match, InstanceZone instance, long now)
    {
        lock (match)
        {
            match.Phase = ArenaPhase.Fighting;
            match.PhaseEndsAt = now + match.Field.FightSeconds;
        }

        await PlaceAsync(match, instance, revive: false);
        await SendTimerAsync(instance, FightTimer, match.Field.FightSeconds);
        await SendAliveCountAsync(match, instance);
    }

    /// <summary>Ends the round when a team has nobody standing or the combat time is over.</summary>
    private async Task SettleRoundAsync(ArenaMatch match, InstanceZone instance, long now)
    {
        int? winner;
        var present = Present(match);

        lock (match)
        {
            winner = match.Phase == ArenaPhase.Fighting ? RoundWinner(match, present, now) : null;
        }

        if (winner is { } roundWinner)
        {
            await EndRoundAsync(match, instance, roundWinner, now);
        }
    }

    /// <summary>The round's winner (0 = drawn), or null while both teams stand and the combat time runs.</summary>
    private static int? RoundWinner(ArenaMatch match, Func<long, bool> present, long now)
    {
        var teamOne = match.Standing(1, present);
        var teamTwo = match.Standing(2, present);

        if (teamOne > 0 && teamTwo > 0 && now < match.PhaseEndsAt)
        {
            return null;
        }

        if (teamOne == teamTwo)
        {
            return 0;
        }

        return teamOne > teamTwo ? 1 : 2;
    }

    private async Task EndRoundAsync(ArenaMatch match, InstanceZone instance, int roundWinner, long now)
    {
        GAME_CLIENT_NTF_BATTLE_FIELD_ROUND_RESULT result;
        bool over;

        lock (match)
        {
            if (roundWinner > 0)
            {
                match.AddWin(roundWinner);
            }

            over = match.Decided;
            if (over)
            {
                match.Winner = match.Leader;
            }

            result = ArenaPackets.RoundResult(match, roundWinner, over);
        }

        log.LogInformation("arena {Uid}: round {Round} -> team {Team}", match.Uid, match.Round, roundWinner);
        await SendAllAsync(instance, PacketType.GameClientNtfBattleFieldRoundResult, result);

        if (over)
        {
            await FinishAsync(match, instance, now);
        }
        else
        {
            await BeginRoundAsync(match, instance, now);
        }
    }

    /// <summary>The next round: everyone back on its feet on its team's waiting spot, the wait runs.</summary>
    private async Task BeginRoundAsync(ArenaMatch match, InstanceZone instance, long now)
    {
        lock (match)
        {
            match.Round++;
            match.Phase = ArenaPhase.Waiting;
            match.PhaseEndsAt = now + match.Field.WaitSeconds;

            foreach (var fighter in match.Fighters)
            {
                fighter.Down = false;
            }
        }

        await PlaceAsync(match, instance, revive: true);
        await SendTimerAsync(instance, WaitTimer, match.Field.WaitSeconds);
        await SendAliveCountAsync(match, instance);
    }

    /// <summary>The match is decided: its record, the closing countdown, then the instance sends everyone back.</summary>
    private async Task FinishAsync(ArenaMatch match, InstanceZone instance, long now)
    {
        lock (match)
        {
            match.Phase = ArenaPhase.Closing;
            match.PhaseEndsAt = now + match.Field.ClosingSeconds;
        }

        lock (instance.Sync)
        {
            instance.Cleared = true;
            instance.ExitAt = match.PhaseEndsAt;
        }

        log.LogInformation("arena {Uid}: match over, winner team {Team}", match.Uid, match.Winner);

        await records.RecordAsync(match);
        await SendTimerAsync(instance, ClosingTimer, match.Field.ClosingSeconds);
    }

    /// <summary>Every fighter inside to its team's waiting spot (<paramref name="revive"/>) or fight start spot.</summary>
    private async Task PlaceAsync(ArenaMatch match, InstanceZone instance, bool revive)
    {
        List<ArenaFighter> inside;
        lock (match)
        {
            inside = match.Fighters
                .Where(fighter => !fighter.Left && instance.Zone.Players.ContainsKey(fighter.CharacterId))
                .ToList();
        }

        foreach (var fighter in inside)
        {
            if (contexts.For(null, fighter.CharacterId, log) is not { } ctx)
            {
                continue;
            }

            if (revive)
            {
                await revival.ReviveAsync(ctx, PlayerRevivalService.ReviveInPlace);
            }

            var warpId = revive ? match.Field.WaitingWarp(fighter.Team) : match.Field.StartWarp(fighter.Team);
            if (warps.Location(warpId) is { } spot)
            {
                await warps.WarpAsync(ctx, spot with { ZoneUid = instance.Uid });
            }
        }
    }

    private static Task SendTimerAsync(InstanceZone instance, int index, long seconds)
    {
        var timer = new _packet_s_start_timer { RemainingTime = Math.Max(0, seconds) * 1000, TimerIndex = index };

        return SendAllAsync(instance, PacketType.GameClientStartTimer, timer);
    }

    private Task SendAliveCountAsync(ArenaMatch match, InstanceZone instance)
    {
        var present = Present(match);
        GAME_CLIENT_NTF_BATTLE_USER_ALIVE_COUNT alive;
        lock (match)
        {
            alive = ArenaPackets.AliveCount(match, present);
        }

        return SendAllAsync(instance, PacketType.GameClientNtfBattleUserAliveCount, alive);
    }

    private static async Task SendAllAsync(InstanceZone instance, PacketType id, IMessage message)
    {
        foreach (var player in instance.Zone.Players.Values.ToList())
        {
            await player.SendToAsync(id, message);
        }
    }

    /// <summary>A fighter stands only while it is inside the match's instance.</summary>
    private Func<long, bool> Present(ArenaMatch match)
    {
        var zone = instances.Find(match.Uid)?.Zone;

        return characterId => zone is not null && zone.Players.ContainsKey(characterId);
    }

    private static int TimerOf(ArenaPhase phase) => phase switch
    {
        ArenaPhase.Waiting => WaitTimer,
        ArenaPhase.Fighting => FightTimer,
        _ => ClosingTimer,
    };
}
