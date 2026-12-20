using Mistgate.Domain.GuildWars;
using Mistgate.Domain.Guilds;
using Mistgate.Game.Combat;
using Mistgate.Game.Dominions;
using Mistgate.Game.GuildWars.Battlefields;
using Mistgate.Game.Guilds;
using Mistgate.Game.World;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.GuildWars.Sabuk;

/// <summary>
/// What the sabuk UI shows: status, castle owner, round fields and their holders (live while fighting, else the stored results),
/// ranking board, selected guilds, fighter rankings and the state of the round 1/2 and round 3 battlefields.
/// </summary>
public sealed class SabukInfoService(
    GuildWarRegistry registry,
    GuildService guilds,
    DominionService dominions,
    GuildWarResultService results)
{
    /// <summary>Rounds before this one are the outpost rounds; this one is the final.</summary>
    private const int FinalRound = 3;

    public CsvRow? Row => Data.Table("GUILD_WAR_SABUK").Rows.FirstOrDefault();

    private GameTables Data => guilds.Data;

    private IEnumerable<GuildWarBattle> Live => registry.BattlesOf(GuildWarKind.Sabuk);

    public IEnumerable<CsvRow> RoundRows(int round) =>
        Data.Table("GUILD_WAR_SABUK_ROUND").Rows.Where(row => row.Int("Round") == round);

    public CsvRow? RoundRow(int roundTid) => Data.Table("GUILD_WAR_SABUK_ROUND").Find("SabukRoundId", roundTid);

    public _sabuk_info SabukInfo() => new()
    {
        SabukStatus = registry.StatusOf(GuildWarKind.Sabuk, SabukService.SiteId),
        BattleStartTime = (ulong)registry.BattleStartOf(GuildWarKind.Sabuk, SabukService.SiteId),
    };

    public async Task<Guild?> OwnerAsync()
    {
        var dominion = await dominions.FindAsync(GuildWarRules.SabukDominionId);
        if (dominion is not { OwnerGuildId: > 0 })
        {
            return null;
        }

        return await guilds.FindAsync(dominion.OwnerGuildId);
    }

    /// <summary>Results of the sabuk cycle running now (or the last one).</summary>
    public async Task<List<GuildWarResult>> CurrentResultsAsync()
    {
        var segment = registry.Current(GuildWarKind.Sabuk, SabukService.SiteId);

        var cycle = segment.Phase == GuildWarPhase.Idle ? 0 : segment.ResultCycle;
        if (cycle == 0)
        {
            cycle = await results.LatestCycleAsync(GuildWarKind.Sabuk);
        }

        return await results.OfCycleAsync(GuildWarKind.Sabuk, SabukService.SiteId, cycle);
    }

    /// <summary>Who holds each round field now (live holder while it runs, else its stored result).</summary>
    public async Task<Dictionary<int, long>> HoldersAsync()
    {
        var stored = await CurrentResultsAsync();
        var holders = stored.ToDictionary(result => result.Slot, result => result.WinnerGuildId);

        foreach (var battle in Live)
        {
            holders[battle.Slot] = battle.HolderGuildId;
        }

        return holders;
    }

    public async Task<WORLD_CLIENT_ACK_SABUK_DOMINION_WAR_INFO> DominionWarInfoAsync()
    {
        var reply = new WORLD_CLIENT_ACK_SABUK_DOMINION_WAR_INFO { SabukInfo = SabukInfo() };
        var holders = await HoldersAsync();

        foreach (var round in Data.Table("GUILD_WAR_SABUK_ROUND").Rows)
        {
            var roundTid = round.Int("SabukRoundId");
            var live = Live.FirstOrDefault(battle => battle.Slot == roundTid);
            var holder = await guilds.FindAsync(holders.GetValueOrDefault(roundTid));

            var info = new _sabuk_dominion_war_info
            {
                SabukRoundTid = roundTid,
                CaptureOccupyGuildInfo = GuildWarViews.SabukGuild(holder),
                ChannelState = live is null ? 0u : 1u,
            };

            var heldOutposts = live?.Objectives
                .Where(objective => objective.Role == GuildWarObjectiveRole.Outpost && objective.OwnerGuildId != 0) ?? [];

            foreach (var outpost in heldOutposts)
            {
                info.OutpostOccupyGuildInfoList.Add(new _sabuk_outpost_occupy_guild_info
                {
                    MonsterTid = outpost.MonsterId,
                    OutpostOccupyGuildInfo = GuildWarViews.SabukGuild(await guilds.FindAsync(outpost.OwnerGuildId)),
                });
            }

            reply.SabukDominionWarInfoList.Add(info);
        }

        return reply;
    }

    public async Task<WORLD_CLIENT_ACK_SABUK_R1R2_POPUP> R1R2PopupAsync()
    {
        var reply = new WORLD_CLIENT_ACK_SABUK_R1R2_POPUP();
        var holders = await HoldersAsync();
        var outpostRounds = Data.Table("GUILD_WAR_SABUK_ROUND").Rows.Where(row => row.Int("Round") < FinalRound);

        foreach (var round in outpostRounds)
        {
            var roundTid = round.Int("SabukRoundId");
            var holderId = holders.GetValueOrDefault(roundTid);
            var outpost = Live
                .FirstOrDefault(battle => battle.Slot == roundTid)?
                .Objectives.FirstOrDefault(objective => objective.Role == GuildWarObjectiveRole.Outpost);

            reply.SabukR1R2PopupInfoList.Add(new _sabuk_r1r2_popup_info
            {
                SabukRoundTid = roundTid,
                CaptureMonsterInfo = new _sabuk_capture_monster_info
                {
                    MonsterTid = round.Int("CaptureMonsterId"),
                    OccupyGuildUid = (ulong)holderId,
                },
                OutpostMonsterInfo = new _sabuk_outpost_monster_info
                {
                    MonsterTid = round.Int("OutPostMonsterId"),
                    OccupyGuildUid = (ulong)(outpost?.OwnerGuildId ?? 0),
                },
            });

            reply.SabukR1R2PopupStageInfoList.Add(new _sabuk_r1r2_popup_stage_info
            {
                SabukRoundTid = roundTid,
                CaptureOccupyGuildInfo = GuildWarViews.SabukGuild(await guilds.FindAsync(holderId)),
            });
        }

        return reply;
    }

    /// <summary>Guilds with sabuk results this cycle, best round first.</summary>
    public async Task<WORLD_CLIENT_ACK_SABUK_RANKING_BOARD_INFO> RankingBoardAsync()
    {
        var owner = await OwnerAsync();
        var reply = new WORLD_CLIENT_ACK_SABUK_RANKING_BOARD_INFO { OccupyGuildUid = (ulong)(owner?.Id ?? 0) };

        var segment = registry.Current(GuildWarKind.Sabuk, SabukService.SiteId);
        if (segment.Phase != GuildWarPhase.Idle)
        {
            reply.BattlePeriodStartTime = (ulong)segment.Cycle;
            reply.BattlePeriodEndTime = (ulong)segment.End;
        }

        var winsByGuild = (await CurrentResultsAsync())
            .Where(result => result.WinnerGuildId > 0)
            .GroupBy(result => result.WinnerGuildId)
            .OrderByDescending(wins => wins.Max(result => result.Round))
            .ThenByDescending(wins => wins.Sum(result => result.WinnerScore));

        foreach (var wins in winsByGuild)
        {
            if (await guilds.FindAsync(wins.Key) is not { } guild)
            {
                continue;
            }

            reply.SabukRankingBoardInfoList.Add(new _sabuk_ranking_board_info
            {
                GuildInfo = GuildWarViews.SabukGuild(guild),
                GuildLevel = guild.Level,
                GuildCombatPoint = await guilds.TotalCombatPointAsync(guild.Id),
                GuildMemberCount = await guilds.MemberCountAsync(guild.Id),
                GuildMemberMaxCount = guilds.MaxMembers(guild.Level),
                SabukRound = wins.Max(result => result.Round),
                Score = (uint)wins.Sum(result => result.WinnerScore),
            });
        }

        return reply;
    }

    /// <summary>Guilds allowed into the running / next round (each round takes the previous round's holders).</summary>
    public async Task<List<long>> SelectedGuildsAsync()
    {
        var segment = registry.Current(GuildWarKind.Sabuk, SabukService.SiteId);
        var round = Math.Max(1, segment.Phase == GuildWarPhase.Ended ? segment.Round + 1 : segment.Round);

        if (round <= 1)
        {
            return [];
        }

        var stored = await CurrentResultsAsync();

        return stored
            .Where(result => result.Round == round - 1 && result.WinnerGuildId > 0)
            .Select(result => result.WinnerGuildId)
            .Distinct()
            .ToList();
    }

    public IEnumerable<_sabuk_user_ranking_info> RankOf(long? characterId)
    {
        if (characterId is not { } id || registry.BattleOf(id) is not { Kind: GuildWarKind.Sabuk } battle)
        {
            return [];
        }

        return GuildWarViews.SabukRanking(battle);
    }

    /// <summary>The battlefield state sent on entering a round 1/2 or round 3 field.</summary>
    public async Task SendZoneEnterInfoAsync(GuildWarBattle battle, PlayerEntity player)
    {
        var captureObjective = battle.Objectives.FirstOrDefault(objective => objective.Role == GuildWarObjectiveRole.Capture);
        var captureMonsterId = captureObjective?.MonsterId
            ?? RoundRow(battle.Slot)?.Int("CaptureMonsterId")
            ?? 0;

        var capture = new _sabuk_capture_monster_info
        {
            MonsterTid = captureMonsterId,
            OccupyGuildUid = (ulong)battle.HolderGuildId,
        };

        var banishTime = (ulong)(battle.HolderSince + (Row?.Int("CaptureBanishTimeSec") ?? 0));

        var buffs = battle.Objectives
            .Where(objective => objective.Role == GuildWarObjectiveRole.Guardian)
            .Select(guardian => new _sabuk_buff_monster_info
            {
                GenPosId = guardian.Tid,
                MonsterTid = guardian.MonsterId,
                RegenTime = (ulong)guardian.RespawnAt,
            })
            .ToList();

        var outposts = battle.Objectives
            .Where(objective => objective.Role == GuildWarObjectiveRole.Outpost)
            .Select(outpost => new _sabuk_outpost_monster_info
            {
                MonsterTid = outpost.MonsterId,
                OccupyGuildUid = (ulong)outpost.OwnerGuildId,
            })
            .ToList();

        if (battle.Round < FinalRound)
        {
            await SendOutpostRoundEnterInfoAsync(battle, player, capture, banishTime, buffs, outposts);
            return;
        }

        await SendFinalRoundEnterInfoAsync(battle, player, capture, banishTime, buffs, outposts);
    }

    private async Task SendOutpostRoundEnterInfoAsync(
        GuildWarBattle battle,
        PlayerEntity player,
        _sabuk_capture_monster_info capture,
        ulong banishTime,
        List<_sabuk_buff_monster_info> buffs,
        List<_sabuk_outpost_monster_info> outposts)
    {
        var notice = new GAME_CLIENT_NTF_SABUK_R1R2_ZONE_ENTER_INFO
        {
            SabukInfo = SabukInfo(),
            CaptureMonsterInfo = capture,
            OutpostMonsterInfo = outposts.FirstOrDefault() ?? new _sabuk_outpost_monster_info(),
            CaptureOccupyBanishTime = banishTime,
        };

        foreach (var guildId in battle.Guilds.Keys)
        {
            if (await guilds.FindAsync(guildId) is { } guild)
            {
                notice.SabukGuildInfoList.Add(GuildWarViews.SabukGuild(guild));
            }
        }

        notice.BuffMonsterInfoList.AddRange(buffs);

        await player.SendToAsync(PacketType.GameClientNtfSabukR1R2ZoneEnterInfo, notice);
    }

    private async Task SendFinalRoundEnterInfoAsync(
        GuildWarBattle battle,
        PlayerEntity player,
        _sabuk_capture_monster_info capture,
        ulong banishTime,
        List<_sabuk_buff_monster_info> buffs,
        List<_sabuk_outpost_monster_info> outposts)
    {
        var notice = new GAME_CLIENT_NTF_SABUK_R3_ZONE_ENTER_INFO
        {
            SabukInfo = SabukInfo(),
            CaptureMonsterInfo = capture,
            CaptureOccupyBanishTime = banishTime,
        };

        var heldStages = GuildWarSpots.Ints(Row?["R3_NeedOwnStageId"] ?? "");

        foreach (var (guildId, camp) in battle.Guilds)
        {
            if (await guilds.FindAsync(guildId) is not { } guild)
            {
                continue;
            }

            // Camp N is the guild that holds the N-th round 2 stage.
            var heldStage = camp >= 1 && camp <= heldStages.Count ? heldStages[camp - 1] : 0;

            notice.SabukR3GuildInfoList.Add(new _sabuk_r3_guild_info
            {
                SabukGuildInfo = GuildWarViews.SabukGuild(guild),
                R2RoundOccupyStageTid = heldStage,
            });
        }

        notice.OutpostMonsterInfoList.AddRange(outposts);
        notice.BuffMonsterInfoList.AddRange(buffs);

        await player.SendToAsync(PacketType.GameClientNtfSabukR3ZoneEnterInfo, notice);
    }
}
