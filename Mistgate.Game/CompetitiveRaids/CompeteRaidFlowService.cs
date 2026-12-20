using Microsoft.Extensions.Logging;
using Google.Protobuf;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Combat.Spawning;
using Mistgate.Game.Combat;
using Mistgate.Game.Instances;
using Mistgate.Game.Objects;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Game.CompetitiveRaids;

/// <summary>
/// The phases of a Competitive Raid. The wait (START_TIMER 1 "Wait Time"), then the fight (START_TIMER 2 "Time Left")
/// with the boss at the heart of the map. The raider who lands the last hit on the boss wins it for its team (a boss
/// killed by no raider goes to the team that dealt it more damage): every raider is told
/// GAME_CLIENT_NTF_COMPETE_DUNGEON_CLEAR {is_win}, the boss drops the raid's reward boxes, the rewards are granted
/// (<see cref="CompeteRaidRewardService"/>) and the reward time runs (START_TIMER 3), at whose end
/// GAME_CLIENT_NTF_COMPETE_FEVER_FINISH carries each raider's result. When the fight time runs out first nobody wins:
/// the boss leaves, everyone gets the defeat rewards and GAME_CLIENT_NTF_COMPETE_DUNGEON_FAIL with its result. Either
/// way the closing countdown follows (START_TIMER 4) and the instance sends everyone back when it is over.
/// </summary>
public sealed class CompeteRaidFlowService(
    CompeteRaidRegistry raids,
    InstanceRegistry instances,
    MonsterAiRegistry monsters,
    RewardBoxDropRegistry boxes,
    CompeteRaidRewardService rewards,
    ILogger<CompeteRaidFlowService> log)
{
    public const int WaitTimer = 1, FightTimer = 2, RewardTimer = 3, ClosingTimer = 4;

    private const string BossSource = "compete-raid";

    /// <summary>One phase step of the raid at <paramref name="now"/> (unix seconds).</summary>
    public async Task StepAsync(CompeteRaid raid, long now)
    {
        await raid.Gate.WaitAsync();
        try
        {
            await StepLockedAsync(raid, now);
        }
        finally
        {
            raid.Gate.Release();
        }
    }

    /// <summary>A monster of the raid died: the boss's death decides the raid.</summary>
    public async Task OnMonsterKilledAsync(CompeteRaid raid, MonsterEntity monster, long now)
    {
        await raid.Gate.WaitAsync();
        try
        {
            if (monster.MonsterId == raid.Def.BossId && instances.Find(raid.Uid) is { } instance)
            {
                await BossDefeatedAsync(raid, instance, monster, now);
            }
        }
        finally
        {
            raid.Gate.Release();
        }
    }

    /// <summary>A raider arrived: the running phase's timer.</summary>
    public Task ShowAsync(PacketContext ctx, CompeteRaid raid)
    {
        int index;
        long left;
        lock (raid)
        {
            index = TimerOf(raid.Phase);
            left = raid.PhaseEndsAt - UnixTime.Now;
        }

        return InstanceTimerService.SendTimerAsync(ctx, index, left);
    }

    /// <summary>The result a raider sees (null outside a decided raid).</summary>
    public static _compete_result_common_info? ResultOf(CompeteRaid raid, long characterId)
    {
        lock (raid)
        {
            var decided = raid.Phase is CompeteRaidPhase.Rewarding or CompeteRaidPhase.Closing;

            return decided && raid.Find(characterId) is not null
                ? CompeteRaidResults.For(raid, characterId, raid.PhaseEndsAt)
                : null;
        }
    }

    private async Task StepLockedAsync(CompeteRaid raid, long now)
    {
        if (instances.Find(raid.Uid) is not { } instance)
        {
            raids.Forget(raid);
            return;
        }

        MarkLeavers(raid);

        CompeteRaidPhase phase;
        long endsAt;
        lock (raid)
        {
            (phase, endsAt) = (raid.Phase, raid.PhaseEndsAt);
        }

        if (phase == CompeteRaidPhase.Waiting && now >= endsAt)
        {
            await BeginFightAsync(raid, instance, now);
        }
        else if (phase == CompeteRaidPhase.Fighting)
        {
            await (now >= endsAt ? FailAsync(raid, instance, now) : EnsureBossAsync(raid, instance));
        }
        else if (phase == CompeteRaidPhase.Rewarding && now >= endsAt)
        {
            await CloseAsync(raid, instance, now, PacketType.GameClientNtfCompeteFeverFinish);
        }
        else if (phase == CompeteRaidPhase.Closing && now >= endsAt)
        {
            raids.Forget(raid);
        }
    }

    /// <summary>Raiders no longer assigned to the raid's instance left it for good.</summary>
    private void MarkLeavers(CompeteRaid raid)
    {
        List<long> gone;
        lock (raid)
        {
            gone = raid.Raiders
                .Where(raider => !raider.Left && instances.Of(raider.CharacterId)?.Uid != raid.Uid)
                .Select(raider => raider.CharacterId)
                .ToList();

            gone.ForEach(characterId => raid.Find(characterId)!.Left = true);
        }

        gone.ForEach(characterId => raids.Release(raid, characterId));
    }

    private async Task BeginFightAsync(CompeteRaid raid, InstanceZone instance, long now)
    {
        lock (raid)
        {
            raid.Phase = CompeteRaidPhase.Fighting;
            raid.PhaseEndsAt = now + raid.Def.FightSeconds;
        }

        await EnsureBossAsync(raid, instance);
        await SendTimerAsync(instance, FightTimer, raid.Def.FightSeconds);
    }

    /// <summary>The boss stands at the heart of the map while the fight runs (again after a restart).</summary>
    private async Task EnsureBossAsync(CompeteRaid raid, InstanceZone instance)
    {
        var zone = instance.Zone;
        if (raid.BossUid != 0 && zone.Monsters.ContainsKey(raid.BossUid))
        {
            return;
        }

        var spot = raid.Def.BossSpot;
        var point = new MonsterSpawnPoint(
            raid.Def.StageId,
            raid.Def.BossId,
            spot[0],
            spot[1],
            spot[2],
            0,
            1,
            MonsterSpawnPoint.NoRespawn,
            BossSource);

        if (await monsters.SpawnAsync(zone, point) is { } boss)
        {
            raid.BossUid = boss.Uid;
        }
    }

    private async Task BossDefeatedAsync(CompeteRaid raid, InstanceZone instance, MonsterEntity boss, long now)
    {
        lock (raid)
        {
            if (raid.Phase != CompeteRaidPhase.Fighting)
            {
                return;
            }

            CreditBossDamage(raid, boss);
            raid.Winner = WinnerOf(raid, boss);
            raid.MvpId = raid.PickMvp()?.CharacterId ?? 0;
            raid.Phase = CompeteRaidPhase.Rewarding;
            raid.PhaseEndsAt = now + raid.Def.RewardSeconds;
        }

        log.LogInformation("compete raid {Uid}: boss down, team {Team} wins", raid.Uid, raid.Winner);

        foreach (var player in instance.Zone.Players.Values.ToList())
        {
            var won = raid.Winner != 0 && raid.Find(player.CharacterId)?.Team == raid.Winner;
            await player.SendToAsync(PacketType.GameClientNtfCompeteDungeonClear, new GAME_CLIENT_NTF_COMPETE_DUNGEON_CLEAR
            {
                IsWin = won,
            });
        }

        await boxes.DropAsync(instance.Zone, boss.MonsterId, boss.Position);
        await rewards.GrantAsync(raid, instance);
        await SendTimerAsync(instance, RewardTimer, raid.Def.RewardSeconds);
    }

    /// <summary>The fight time ran out before the boss fell: nobody wins, the boss leaves.</summary>
    private async Task FailAsync(CompeteRaid raid, InstanceZone instance, long now)
    {
        lock (raid)
        {
            raid.Winner = 0;
            raid.MvpId = raid.PickMvp()?.CharacterId ?? 0;
        }

        if (raid.BossUid != 0)
        {
            await monsters.DespawnAsync(instance.Zone, raid.BossUid);
        }

        log.LogInformation("compete raid {Uid}: time over, nobody wins", raid.Uid);

        await rewards.GrantAsync(raid, instance);
        await CloseAsync(raid, instance, now, PacketType.GameClientNtfCompeteDungeonFail);
    }

    /// <summary>The result to every raider inside (<paramref name="resultPacket"/>), then the closing countdown.</summary>
    private async Task CloseAsync(CompeteRaid raid, InstanceZone instance, long now, PacketType resultPacket)
    {
        lock (raid)
        {
            raid.Phase = CompeteRaidPhase.Closing;
            raid.PhaseEndsAt = now + raid.Def.ClosingSeconds;
        }

        lock (instance.Sync)
        {
            instance.Cleared = true;
            instance.ExitAt = raid.PhaseEndsAt;
        }

        foreach (var player in instance.Zone.Players.Values.ToList())
        {
            if (ResultOf(raid, player.CharacterId) is not { } info)
            {
                continue;
            }

            IMessage result = resultPacket == PacketType.GameClientNtfCompeteDungeonFail
                ? new GAME_CLIENT_NTF_COMPETE_DUNGEON_FAIL { CommonInfo = info }
                : new GAME_CLIENT_NTF_COMPETE_FEVER_FINISH { CommonInfo = info };
            await player.SendToAsync(resultPacket, result);
        }

        await SendTimerAsync(instance, ClosingTimer, raid.Def.ClosingSeconds);
    }

    /// <summary>Each raider's share of the damage the boss took.</summary>
    private static void CreditBossDamage(CompeteRaid raid, MonsterEntity boss)
    {
        lock (boss)
        {
            foreach (var (characterId, damage) in boss.DamageBy)
            {
                if (raid.Find(characterId) is { } raider)
                {
                    raider.BossDamage += damage;
                }
            }
        }
    }

    /// <summary>The team of the last hit; a boss no raider finished goes to the team that dealt it more damage.</summary>
    private static int WinnerOf(CompeteRaid raid, MonsterEntity boss)
    {
        if (raid.Find(boss.KilledBy) is { } lastHitter)
        {
            return lastHitter.Team;
        }

        var teamA = raid.Raiders.Where(raider => raider.Team == 1).Sum(raider => raider.BossDamage);
        var teamB = raid.Raiders.Where(raider => raider.Team == 2).Sum(raider => raider.BossDamage);

        return teamA == teamB ? 0 : teamA > teamB ? 1 : 2;
    }

    private static async Task SendTimerAsync(InstanceZone instance, int index, long seconds)
    {
        var timer = new _packet_s_start_timer { RemainingTime = Math.Max(0, seconds) * 1000, TimerIndex = index };

        foreach (var player in instance.Zone.Players.Values.ToList())
        {
            await player.SendToAsync(PacketType.GameClientStartTimer, timer);
        }
    }

    private static int TimerOf(CompeteRaidPhase phase) => phase switch
    {
        CompeteRaidPhase.Waiting => WaitTimer,
        CompeteRaidPhase.Fighting => FightTimer,
        CompeteRaidPhase.Rewarding => RewardTimer,
        _ => ClosingTimer,
    };
}
