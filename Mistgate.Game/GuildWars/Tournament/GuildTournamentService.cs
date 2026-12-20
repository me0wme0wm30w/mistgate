using Microsoft.Extensions.Logging;
using Mistgate.Config;
using Mistgate.Game.Combat;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.GuildWars.Battlefields;
using Mistgate.Game.Guilds;
using Mistgate.Game.World;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.GuildWars.Tournament;

/// <summary>
/// Guild tournament as a guild war:
/// <list type="bullet">
/// <item>a new cycle's application clears the old entries (<see cref="GuildTournamentEntryService"/>); when matching opens the
/// bracket is mailed to every master (too few guilds = cancelled);</item>
/// <item>knockout rounds per world: round 1 pairs the entries in application order, later rounds the previous round's winners;
/// a guild without an opponent advances. Each match is its own instance; the fight itself is
/// <see cref="GuildTournamentFieldService"/>;</item>
/// <item>the higher score at the end wins (tie: team 1) unless the game was called; round, personal and MVP rewards go by mail,
/// and after the final the champion is announced to everyone.</item>
/// </list>
/// </summary>
public sealed class GuildTournamentService(
    GuildWarBattlefieldService battlefields,
    GuildWarResultService results,
    GuildTournamentEntryService entries,
    GuildTournamentFieldService field,
    GuildService guilds,
    ServerConfig config,
    ILogger<GuildTournamentService> log) : IGuildWar
{
    public const int SiteId = 1;

    private const int Team1 = 1;
    private const int Team2 = 2;
    private const int RewardSlots = 3;
    private const int MoneyRewardType = 1;

    public GuildWarKind Kind => GuildWarKind.Tournament;

    public int Rounds => Data.Table("GUILD_TOURNAMENT_ROUND").Rows.Count;

    private GameTables Data => guilds.Data;

    public async Task OnPhaseAsync(GuildWarSegment segment)
    {
        if (segment.Phase == GuildWarPhase.Application)
        {
            var cleared = await entries.ClearAsync();
            var end = DateTimeOffset.FromUnixTimeSeconds(segment.End);

            log.LogInformation("tournament: application open until {End:u} ({Old} old entries cleared)", end, cleared);
        }

        if (segment.Phase == GuildWarPhase.Matched)
        {
            await OpenBracketAsync(segment);
        }
    }

    /// <summary>The guilds of a round in bracket order, grouped per world (guilds only meet guilds of their own world).</summary>
    public async Task<List<(int World, List<long> Guilds)>> ParticipantsAsync(GuildWarSegment segment)
    {
        var guildIds = await RoundGuildIdsAsync(segment);
        var worlds = new List<(int World, List<long> Guilds)>();

        foreach (var guildId in guildIds)
        {
            if (await guilds.FindAsync(guildId) is not { } guild)
            {
                continue;
            }

            var worldIndex = worlds.FindIndex(world => world.World == guild.WorldId);
            if (worldIndex < 0)
            {
                worlds.Add((guild.WorldId, [guildId]));
            }
            else
            {
                worlds[worldIndex].Guilds.Add(guildId);
            }
        }

        return worlds;
    }

    /// <summary>Open the matches of a round: one instance per pair; a guild left without an opponent advances at once.</summary>
    public async Task<List<GuildWarBattle>> OpenAsync(GuildWarSegment segment)
    {
        var battles = new List<GuildWarBattle>();

        foreach (var (worldId, guildIds) in await ParticipantsAsync(segment))
        {
            for (var i = 0; i < guildIds.Count; i += 2)
            {
                var slot = i / 2 + 1;

                if (i + 1 < guildIds.Count)
                {
                    battles.Add(OpenMatch(segment, worldId, slot, guildIds[i], guildIds[i + 1]));
                }
                else
                {
                    await AdvanceWithoutOpponentAsync(segment, worldId, slot, guildIds[i]);
                }
            }
        }

        return battles;
    }

    public Task OnBattleStartAsync(GuildWarBattle battle) => field.OnBattleStartAsync(battle);

    public Task TickAsync(GuildWarBattle battle, long now) => field.TickAsync(battle, now);

    public Task OnObjectiveKilledAsync(
        GuildWarBattle battle,
        GuildWarObjective objective,
        MonsterEntity monster,
        PlayerEntity killer,
        long guildId) =>
        field.OnObjectiveKilledAsync(battle, objective, killer, guildId);

    public Task OnPlayerKillAsync(GuildWarBattle battle, PlayerEntity killer, long killerGuild, long victimGuild) =>
        field.OnPlayerKillAsync(battle, killer, killerGuild, victimGuild);

    public async Task SettleAsync(GuildWarBattle battle)
    {
        var guildIds = battle.Guilds
            .OrderBy(entry => entry.Value)
            .Select(entry => entry.Key)
            .ToList();

        if (guildIds.Count == 0)
        {
            return;
        }

        var called = battle.WinnerGuildId > 0;
        if (!called)
        {
            battle.WinnerGuildId = guildIds
                .OrderByDescending(guildId => battle.GuildScore.GetValueOrDefault(guildId))
                .ThenBy(battle.CampOf)
                .First();
        }

        var winner = battle.WinnerGuildId;
        var loser = guildIds.FirstOrDefault(guildId => guildId != winner);

        if (!await results.SaveAsync(battle, winner, loser, called))
        {
            return;
        }

        await MailRewardsAsync(battle, winner);
        await AnnounceAsync(battle, winner);

        log.LogInformation(
            "tournament r{Round} match {Slot}: guild {Winner} beat {Loser} ({A}:{B}){Called}",
            battle.Round,
            battle.Slot,
            winner,
            loser,
            battle.GuildScore.GetValueOrDefault(winner),
            battle.GuildScore.GetValueOrDefault(loser),
            called ? " called game" : "");
    }

    public Task SendZoneEnterInfoAsync(GuildWarBattle battle, PlayerEntity player, long guildId) =>
        player.SendToAsync(PacketType.GameClientNtfGuildTournamentZoneEnterInfo, entries.TournamentInfo());

    public Task BroadcastStatusAsync(GuildWarSegment segment)
    {
        var notice = new WORLD_CLIENT_NTF_GUILD_TOURNAMENT_INFO { GuildTournamentInfo = entries.TournamentInfo() };

        return battlefields.BroadcastAllAsync(PacketType.WorldClientNtfGuildTournamentInfo, notice);
    }

    private int Info0(string column) => entries.Info0(column);

    private async Task OpenBracketAsync(GuildWarSegment segment)
    {
        var applied = await entries.EntriesAsync();
        var minimum = config.GuildTournamentMinGuilds > 0
            ? config.GuildTournamentMinGuilds
            : Math.Max(2, Info0("GuildEntryNumber_Min"));

        if (!segment.Forced && applied.Count < minimum)
        {
            log.LogInformation("tournament: only {Count} guilds applied (min {Min}): cancelled", applied.Count, minimum);
            return;
        }

        foreach (var entry in applied)
        {
            if (await guilds.FindAsync(entry.GuildId) is { } guild)
            {
                await results.Mail.SendPresetAsync(guild.MasterId, Info0("MatchMailPresetId"));
            }
        }

        var notice = new WORLD_CLIENT_NTF_GUILD_TOURNAMENT_SELECTED_GUILD_INFO();
        var selected = applied.Select(entry => new _guild_tournament_selected_guild_info { GuildUid = (ulong)entry.GuildId });

        notice.GuildTournamentSelectedGuildInfoList.AddRange(selected);
        await battlefields.BroadcastAllAsync(PacketType.WorldClientNtfGuildTournamentSelectedGuildInfo, notice);
    }

    /// <summary>Round 1 takes the entries in application order, later rounds the previous round's winners.</summary>
    private async Task<List<long>> RoundGuildIdsAsync(GuildWarSegment segment)
    {
        var previousRound = segment.Round > 1 ? await results.RoundAsync(segment, segment.Round - 1) : [];

        if (previousRound.Count > 0)
        {
            return previousRound
                .OrderBy(match => match.WorldId)
                .ThenBy(match => match.Slot)
                .Select(match => match.WinnerGuildId)
                .Where(guildId => guildId > 0)
                .ToList();
        }

        var applied = await entries.EntriesAsync();

        return applied.Select(entry => entry.GuildId).ToList();
    }

    private GuildWarBattle OpenMatch(GuildWarSegment segment, int worldId, int slot, long team1, long team2)
    {
        var battle = battlefields.NewInstanceBattle(segment, Info0("StageId"), slot, openEntry: false, worldId);
        battle.Guilds[team1] = Team1;
        battle.Guilds[team2] = Team2;

        foreach (var team in Data.Table("GUILD_TOURNAMENT_TEAM").Rows)
        {
            battlefields.SetEntry(battle, team.Int("TeamId"), team.Int("EnterWarpLocationId"));
        }

        battlefields.Registry.Add(battle);

        return battle;
    }

    /// <summary>No opponent: the guild advances, stored as a won match without a battlefield.</summary>
    private async Task AdvanceWithoutOpponentAsync(GuildWarSegment segment, int worldId, int slot, long guildId)
    {
        var stage = Info0("StageId");
        var bye = new GuildWarBattle
        {
            Id = battlefields.Registry.NewBattleId(),
            Kind = Kind,
            SiteId = SiteId,
            Round = segment.Round,
            StageId = stage,
            Zone = new Zone(0, stage),
            Slot = slot,
            Cycle = segment.Cycle,
            Forced = segment.Forced,
            WorldId = worldId,
        };

        await results.SaveAsync(bye, guildId, 0);

        log.LogInformation("tournament r{Round}: guild {Guild} advances without opponent", segment.Round, guildId);
    }

    private async Task MailRewardsAsync(GuildWarBattle battle, long winner)
    {
        if (Data.Table("GUILD_TOURNAMENT_ROUND").Find("RoundId", battle.Round) is not { } round)
        {
            return;
        }

        var cutLine = Info0("Reward_CutLineScore");

        foreach (var user in battle.Users.Values)
        {
            var won = user.GuildId == winner;

            if (RewardRow(round.Int(won ? "WinRewardId" : "LoseRewardId")) is { } guildReward)
            {
                await MailRewardAsync(user.CharacterId, guildReward, cutLine: false);
            }

            await MailPersonalRewardAsync(round, user, won, cutLine);
        }

        if (battle.Mvp() is { } mvp && RewardRow(round.Int("MVPRewardId")) is { } mvpReward)
        {
            await MailRewardAsync(mvp.CharacterId, mvpReward, cutLine: false);
        }
    }

    /// <summary>Personal reward by score; below the cut line only the cut-line mail is sent.</summary>
    private async Task MailPersonalRewardAsync(CsvRow round, GuildWarUserScore user, bool won, int cutLine)
    {
        var group = round.Int(won ? "WinPersonalRewardGroup" : "LosePersonalRewardGroup");
        var groupRows = Data.Table("GUILD_TOURNAMENT_REWARD").Rows
            .Where(row => group > 0 && row.Int("RewardGroup") == group)
            .ToList();

        var personal = groupRows.FirstOrDefault(row =>
            user.Total >= row.Long("TournamentPointMin") && user.Total <= row.Long("TournamentPointMax"));

        if (user.Total < cutLine)
        {
            if ((personal ?? groupRows.LastOrDefault()) is { } cutLineReward)
            {
                await MailRewardAsync(user.CharacterId, cutLineReward, cutLine: true);
            }

            return;
        }

        if (personal is not null)
        {
            await MailRewardAsync(user.CharacterId, personal, cutLine: false);
        }
    }

    private CsvRow? RewardRow(int id) => id <= 0 ? null : Data.Table("GUILD_TOURNAMENT_REWARD").Find("RewardId", id);

    /// <summary>Mails a reward row: money and items are attached; a cut-line reward is only its cut-line mail.</summary>
    private async Task MailRewardAsync(long characterId, CsvRow reward, bool cutLine)
    {
        if (cutLine)
        {
            await results.Mail.SendPresetAsync(characterId, reward.Int("CutLine_MailPresetId"));
            return;
        }

        var items = new List<(int, int)>();
        var costs = new List<(int, long)>();

        for (var slot = 1; slot <= RewardSlots; slot++)
        {
            var id = reward.Int($"RewardId0{slot}");
            var count = reward.Long($"RewardCount0{slot}");
            if (id <= 0 || count <= 0)
            {
                continue;
            }

            if (reward.Int($"RewardType0{slot}") == MoneyRewardType)
            {
                costs.Add((id, count));
            }
            else
            {
                items.Add((id, (int)count));
            }
        }

        await results.Mail.SendPresetAsync(characterId, reward.Int("MailPresetId"), items, costs);
    }

    private async Task AnnounceAsync(GuildWarBattle battle, long winner)
    {
        var mvp = battle.Mvp();
        var result = new GAME_CLIENT_NTF_RESULT_GUILD_TOURNAMENT_TO_BATTLE_USER
        {
            WinGuildUid = (ulong)winner,
            MvpUserUid = (ulong)(mvp?.CharacterId ?? 0),
            MvpUserName = mvp?.Name ?? "",
            Num = entries.TournamentNum(battle.Cycle, battle.Forced),
        };

        result.UserRankingInfoList.AddRange(GuildWarViews.TournamentRanking(battle));
        await battle.Zone.SendAllAsync(PacketType.GameClientNtfResultGuildTournamentToBattleUser, result);

        if (battle.Round < Rounds || await guilds.FindAsync(winner) is not { } champion)
        {
            return;
        }

        var finalResult = new WORLD_CLIENT_NTF_GUILD_TOURNAMENT_FINAL_RESULT_TO_ALL_USER
        {
            Num = result.Num,
            WinGuildInfo = GuildWarViews.TournamentGuild(champion),
        };

        await battlefields.BroadcastAllAsync(
            PacketType.WorldClientNtfGuildTournamentFinalResultToAllUser,
            finalResult,
            battle.WorldId);
    }
}
