using Mistgate.Domain.Content;
using Mistgate.Game.Achievements;
using Mistgate.Game.Characters;

namespace Mistgate.Game.Arena;

/// <summary>
/// Each fighter's Arena record when a match ends (ContentKinds.Arena): matches won, lost and drawn, and the latest
/// matches (time, field, result, defeats). The fighters who played to the end count it on the Arena play-data counters
/// (a win, a loss, every match played to the end); a fighter who left lost the match and counts nothing there.
/// </summary>
public sealed class ArenaRecordService(ContentProgressService progress, PlayDataService playData)
{
    private const int HistoryKey = 0;
    private const int MaxLoggedMatches = 30;

    public async Task RecordAsync(ArenaMatch match)
    {
        List<(ArenaFighter Fighter, ArenaResult Result)> outcomes;
        lock (match)
        {
            outcomes = match.Fighters.Select(fighter => (fighter, match.ResultOf(fighter))).ToList();
        }

        var now = UnixTime.Now;
        foreach (var (fighter, result) in outcomes)
        {
            await CountAsync(fighter.CharacterId, result, now);
            await LogAsync(fighter.CharacterId, $"{now}:{match.Field.Id}:{(int)result}:{fighter.Kills}", now);
        }

        await progress.SaveAsync();

        var finished = outcomes.Where(outcome => !outcome.Fighter.Left);
        foreach (var (fighter, result) in finished)
        {
            var events = PlayDataEvents.ArenaMatchFinished(result == ArenaResult.Win, result == ArenaResult.Loss);
            await playData.RecordAsync(null, fighter.CharacterId, events);
        }
    }

    /// <summary>Matches the character won, lost and drew.</summary>
    public async Task<(long Wins, long Losses, long Draws)> TotalsAsync(long characterId)
    {
        var wins = await progress.FindAsync(characterId, ContentKinds.Arena, (int)ArenaResult.Win);
        var losses = await progress.FindAsync(characterId, ContentKinds.Arena, (int)ArenaResult.Loss);
        var draws = await progress.FindAsync(characterId, ContentKinds.Arena, (int)ArenaResult.Draw);

        return (wins?.Value ?? 0, losses?.Value ?? 0, draws?.Value ?? 0);
    }

    /// <summary>The character's latest matches, newest first ("time:fieldId:result:defeats").</summary>
    public async Task<IReadOnlyList<string>> HistoryAsync(long characterId)
    {
        var history = await progress.FindAsync(characterId, ContentKinds.Arena, HistoryKey);

        return history?.Data.Split(';', StringSplitOptions.RemoveEmptyEntries).Reverse().ToList() ?? [];
    }

    private async Task CountAsync(long characterId, ArenaResult result, long now)
    {
        var row = await progress.GetAsync(characterId, ContentKinds.Arena, (int)result);
        row.Value++;
        row.Time = now;
        ContentProgressService.Touch(row);
    }

    private async Task LogAsync(long characterId, string entry, long now)
    {
        var history = await progress.GetAsync(characterId, ContentKinds.Arena, HistoryKey);
        var entries = history.Data
            .Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Append(entry)
            .TakeLast(MaxLoggedMatches);

        history.Data = string.Join(';', entries);
        history.Time = now;
        ContentProgressService.Touch(history);
    }
}
