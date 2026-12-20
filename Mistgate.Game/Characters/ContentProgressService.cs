using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Content;
using Mistgate.Persistence;

namespace Mistgate.Game.Characters;

/// <summary>Read/write <see cref="ContentProgress"/> rows (tracked on the scoped DbContext; save with <see cref="SaveAsync"/>).</summary>
public sealed class ContentProgressService(GameDbContext db)
{
    private const int SecondsPerDay = 86400;

    /// <summary>LimitCountType values.</summary>
    private const int Daily = 1, Weekly = 2, Monthly = 3;

    private DbSet<ContentProgress> Set => db.Set<ContentProgress>();

    public async Task<ContentProgress?> FindAsync(long characterId, string kind, long key)
    {
        var pending = Set.Local.FirstOrDefault(p => p.CharacterId == characterId && p.Kind == kind && p.Key == key);
        if (pending is not null)
        {
            return pending;
        }

        return await Set.FirstOrDefaultAsync(p => p.CharacterId == characterId && p.Kind == kind && p.Key == key);
    }

    /// <summary>Existing row or a new tracked one.</summary>
    public async Task<ContentProgress> GetAsync(long characterId, string kind, long key)
    {
        var row = await FindAsync(characterId, kind, key);
        if (row is null)
        {
            row = new ContentProgress { CharacterId = characterId, Kind = kind, Key = key };
            Set.Add(row);
        }

        return row;
    }

    public async Task<List<ContentProgress>> ListAsync(long characterId, string kind)
    {
        var rows = await Set.Where(p => p.CharacterId == characterId && p.Kind == kind).ToListAsync();

        var unsaved = Set.Local
            .Where(p => p.CharacterId == characterId && p.Kind == kind && !rows.Contains(p))
            .ToList();
        rows.AddRange(unsaved);

        return rows;
    }

    public void Remove(ContentProgress progress) => Set.Remove(progress);

    public static void Touch(ContentProgress progress) => progress.UpdatedAt = DateTime.UtcNow;

    public Task SaveAsync() => db.SaveChangesAsync();

    /// <summary>
    /// Purchase-limit reset period (LimitCountType): 1 daily, 2 weekly, 3 monthly, anything else never resets.
    /// Returns the unix time the period containing <paramref name="at"/> ends (0 = never).
    /// </summary>
    public static long PeriodEnd(int limitCountType, long at)
    {
        var day = DateTimeOffset.FromUnixTimeSeconds(at).UtcDateTime.Date;

        DateTime? end = limitCountType switch
        {
            Daily => day.AddDays(1),
            Weekly => day.AddDays(7 - DaysSinceMonday(day)),
            Monthly => new DateTime(day.Year, day.Month, 1).AddMonths(1),
            _ => null,
        };

        return end is null ? 0 : new DateTimeOffset(end.Value, TimeSpan.Zero).ToUnixTimeSeconds();
    }

    /// <summary>Zero the counter when its period (see <see cref="PeriodEnd"/>) has rolled over since <see cref="ContentProgress.Time"/>.</summary>
    public static void ResetIfExpired(ContentProgress progress, int limitCountType)
    {
        if (progress.Time == 0)
        {
            return;
        }

        var end = PeriodEnd(limitCountType, progress.Time);
        if (end != 0 && UnixTime.Now >= end)
        {
            progress.Value = 0;
            progress.Time = 0;
        }
    }

    public static bool SameDay(long firstTime, long secondTime) =>
        firstTime / SecondsPerDay == secondTime / SecondsPerDay;

    public static long NextDay(long now) => (now / SecondsPerDay + 1) * SecondsPerDay;

    public static int[] Ints(string data)
    {
        return data
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => int.TryParse(part, out var value) ? value : 0)
            .ToArray();
    }

    public static string Join(IEnumerable<int> values) => string.Join(',', values);

    private static int DaysSinceMonday(DateTime day) => ((int)day.DayOfWeek + 6) % 7;
}
