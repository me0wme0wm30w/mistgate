using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Content;
using Mistgate.Game.Characters;
using Mistgate.Game.Combat;
using Mistgate.Game.World;
using Mistgate.GameData;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.DeadValley;

/// <summary>
/// Dead Valley. Seasons come from <see cref="DeadValleySeasonRegistry"/> (which also pays the season ranking rewards);
/// the season score is the sum of the battle scores earned in it. The season
/// score, the battle count and the battle log persist as one progress row (key = season id,
/// Data = "time:rank:point:kills:deaths:mvp;..."). Live battles and their scoring are in
/// <see cref="DeadValleyBattleRegistry"/>; a battle ends with its team ranking, rank / MVP rewards and
/// GAME_CLIENT_DEADVALLEY_BATTLE_RESULT. A fighter leaving before its battle time is over gets no score and no reward.
/// </summary>
public sealed class DeadValleyService(
    DeadValleyWaveRegistry waves,
    ContentProgressService progress,
    GameDbContext db,
    DeadValleyRulesRegistry rules,
    DeadValleyBattleRegistry battles,
    DeadValleyRewardService valleyRewards,
    DeadValleySeasonRegistry seasons,
    WorldService world)
{
    private const int MaxLoggedBattles = 30;

    public CsvRow? Info => rules.Info;

    public int PromotionScore => rules.RewardMinScore;

    /// <summary>The current season (<see cref="DeadValleySeasonRegistry"/>).</summary>
    public DeadValleySeason Season() => seasons.Current(DateTime.UtcNow);

    public async Task<(long Score, int Rank)> ScoreAsync(long characterId, int season)
    {
        var mine = (await progress.FindAsync(characterId, ContentKinds.DeadValley, season))?.Value ?? 0;

        var better = await db.Set<ContentProgress>()
            .AsNoTracking()
            .CountAsync(row => row.Kind == ContentKinds.DeadValley && row.Key == season && row.Value > mine);

        return (mine, mine > 0 ? better + 1 : 0);
    }

    /// <summary>
    /// The character's battle time is over: the battle score goes to the season, the battle to the log, the rank / MVP
    /// rewards are granted and GAME_CLIENT_DEADVALLEY_BATTLE_RESULT is sent (to the character's live session, when online). Nothing
    /// happens when the character has no battle left to finish (it was already finished or forfeited). The finished
    /// battle (and an MVP) counts on the Valley of Life and Death play-data counters (<see cref="DeadValleyRewardService"/>).
    /// </summary>
    public async Task FinishBattleAsync(long characterId)
    {
        if (battles.Finish(characterId) is not { } outcome)
        {
            return;
        }

        await LogBattleAsync(characterId, outcome.TeamRank, outcome.Score, outcome.Kills, outcome.Deaths, outcome.IsMvp);

        var (bag, rankItems, mvpItems) = await valleyRewards.GrantAsync(outcome);
        if (world.Find(characterId) is not { } player || player.Session.CharacterId != characterId)
        {
            return;
        }

        var result = new GAME_CLIENT_DEADVALLEY_BATTLE_RESULT
        {
            WinPartyHeaderType = outcome.WinningTeam,
            MvpNickname = outcome.MvpName,
        };
        result.TeamResultList.AddRange(outcome.Teams);
        result.RewardUpdateItems.AddRange(bag.ItemViews);
        result.GetRewardItems.AddRange(rankItems);
        result.GetMvpRewardItems.AddRange(mvpItems);

        await player.SendToAsync(PacketType.GameClientDeadvalleyBattleResult, result);
    }

    /// <summary>The character left while its battle was running: logged with no score, ranked last.</summary>
    public async Task ForfeitBattleAsync(long characterId)
    {
        var fighter = battles.Forfeit(characterId);

        await LogBattleAsync(characterId, LastRank(), 0, fighter?.Kills ?? 0, fighter?.Deaths ?? 0, false);
    }

    public async Task<List<_dead_valley_battle_log>> LogAsync(long characterId)
    {
        var season = Season().Id;

        var seasonProgress = await progress.FindAsync(characterId, ContentKinds.DeadValley, season);
        if (seasonProgress is null)
        {
            return [];
        }

        return seasonProgress.Data
            .Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(ParseLogEntry)
            .OrderByDescending(log => log.Time)
            .ToList();
    }

    /// <summary>
    /// Minimap icons on the map of the character's battle; before the schedule first checked the battle, those of the
    /// moments already reached (IconPlaceTime = seconds of battle time left).
    /// </summary>
    public IEnumerable<int> MinimapObjects(long characterId, ContentProgress stay)
    {
        var battle = battles.Battles.FirstOrDefault(candidate => Fights(candidate, characterId));
        if (battle is not null && waves.Icons(battle.ZoneUid) is { } icons)
        {
            return icons;
        }

        return stay.Time > 0 ? waves.PlacedIcons((int)stay.Value, Math.Max(0, stay.Time - UnixTime.Now)) : [];
    }

    /// <summary>The character is a fighter of the battle whose battle time still runs (read under the battle's lock).</summary>
    private static bool Fights(DeadValleyBattle battle, long characterId)
    {
        lock (battle)
        {
            return battle.Find(characterId) is { Finished: false };
        }
    }

    /// <summary>One battle into the season: its score added, one more battle, a log entry (the latest kept).</summary>
    private async Task LogBattleAsync(long characterId, int rank, int score, int kills, int deaths, bool mvp)
    {
        var season = Season().Id;
        var seasonProgress = await progress.GetAsync(characterId, ContentKinds.DeadValley, season);

        seasonProgress.Value += score;
        seasonProgress.Value2++;

        var entry = $"{UnixTime.Now}:{rank}:{score}:{kills}:{deaths}:{(mvp ? 1 : 0)}";
        var entries = seasonProgress.Data
            .Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Append(entry)
            .TakeLast(MaxLoggedBattles);

        seasonProgress.Data = string.Join(';', entries);
        seasonProgress.Time = UnixTime.Now;
        ContentProgressService.Touch(seasonProgress);
        await progress.SaveAsync();
    }

    /// <summary>The rank after every team (a battle without a standing).</summary>
    private int LastRank() => rules.TeamCount;

    private static _dead_valley_battle_log ParseLogEntry(string entry)
    {
        var fields = entry
            .Split(':')
            .Select(field => long.TryParse(field, out var value) ? value : 0)
            .ToArray();

        return new _dead_valley_battle_log
        {
            Time = fields.ElementAtOrDefault(0),
            Rank = (int)fields.ElementAtOrDefault(1),
            Point = (int)fields.ElementAtOrDefault(2),
            KillPoint = (int)fields.ElementAtOrDefault(3),
            DeathPoint = (int)fields.ElementAtOrDefault(4),
            IsMvp = fields.ElementAtOrDefault(5) == 1,
        };
    }
}
