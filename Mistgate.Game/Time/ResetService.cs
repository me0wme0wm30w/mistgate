using Microsoft.EntityFrameworkCore;
using Google.Protobuf;
using Mistgate.Domain.Characters;
using Mistgate.Domain.Content;
using Mistgate.Game.Achievements;
using Mistgate.Game.Characters;
using Mistgate.Game.Instances;
using Mistgate.Game.World;
using Mistgate.GameData;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Time;

/// <summary>
/// Daily / weekly reset of one character's persisted counters, idempotent: the applied boundary is stored on the
/// profile and a reset only runs when a newer boundary has passed (<see cref="ResetClockRegistry"/> decides the
/// boundaries and calls this on world entry and when one passes).
/// Daily: daily purchase limits (npc / ui / guild shop), NPC shop refresh counts, gacha day counters, guild daily missions,
/// daily quests, daily PK kill / death and ad counters; monthly limits on the first daily reset of a month. Each daily
/// reset is a day played: it counts on the daily login play-data counter.
/// Weekly: weekly purchase limits and weekly quests. Dungeon tickets refill lazily at their own hour
/// (<see cref="DungeonService"/>) and are re-pushed. Online players get the refreshed data pushed.
/// </summary>
public sealed class ResetService(
    GameDbContext db,
    ProfileService profiles,
    ContentProgressService progress,
    DungeonService dungeons,
    GameTables data,
    ResetClockRegistry clock,
    PlayDataService playData)
{
    /// <summary>ContentProgress kinds whose Value2 holds the LimitCountType (1 daily, 2 weekly, 3 monthly) of a purchase counter.</summary>
    public static readonly string[] LimitKinds =
    [
        ContentKinds.NpcShopLimit,
        ContentKinds.UiShopLimit,
        ContentKinds.GuildShopLimit,
    ];

    /// <summary>Guild daily mission progress kind (GuildDailyMissionDataHandler).</summary>
    public const string GuildDailyKind = "guild.daily";

    private const int LimitDaily = 1;
    private const int LimitWeekly = 2;
    private const int LimitMonthly = 3;

    /// <summary>Apply every missed reset to <paramref name="characterId"/>; push the refreshed state to <paramref name="online"/>.</summary>
    public async Task<(bool Daily, bool Weekly)> ApplyAsync(
        long characterId,
        PlayerEntity? online = null,
        bool forcePush = false)
    {
        var now = UnixTime.Now;
        var dailyBoundary = clock.LastDaily(now);
        var weeklyBoundary = clock.LastWeekly(now);

        var profile = await profiles.GetAsync(characterId);
        var dailyDue = profile.LastDailyResetAt < dailyBoundary;
        var weeklyDue = profile.LastWeeklyResetAt < weeklyBoundary;

        if (dailyDue)
        {
            await DailyAsync(characterId, profile, dailyBoundary);
        }

        if (weeklyDue)
        {
            await WeeklyAsync(characterId, weeklyBoundary);
        }

        if (dailyDue)
        {
            profile.LastDailyResetAt = dailyBoundary;
            await playData.TrackAsync(null, characterId, PlayDataEvents.LoggedInToday());
        }

        if (weeklyDue)
        {
            profile.LastWeeklyResetAt = weeklyBoundary;
        }

        await db.SaveChangesAsync();

        if (online is not null && (dailyDue || weeklyDue || forcePush))
        {
            await PushAsync(characterId, online);
        }

        return (dailyDue, weeklyDue);
    }

    private async Task DailyAsync(long characterId, CharacterProfile profile, long boundary)
    {
        var lastResetMonth = DateTimeOffset.FromUnixTimeSeconds(profile.LastDailyResetAt).Month;
        var boundaryMonth = DateTimeOffset.FromUnixTimeSeconds(boundary).Month;
        var isNewMonth = profile.LastDailyResetAt == 0 || lastResetMonth != boundaryMonth;

        int[] limitTypes = isNewMonth ? [LimitDaily, LimitMonthly] : [LimitDaily];
        await ResetLimitsAsync(characterId, boundary, limitTypes);

        foreach (var refresh in await StaleAsync(characterId, ContentKinds.NpcShopRefresh, boundary))
        {
            refresh.Value = 0;
            ContentProgressService.Touch(refresh);
        }

        foreach (var gacha in await StaleAsync(characterId, ContentKinds.Gacha, boundary))
        {
            gacha.Value = 0;
            gacha.Value2 = 0;
            ContentProgressService.Touch(gacha);
        }

        foreach (var mission in await StaleAsync(characterId, GuildDailyKind, boundary))
        {
            progress.Remove(mission);
        }

        await DropQuestsAsync(characterId, DailyQuestIds());

        profile.DailyKillCount = 0;
        profile.DailyDeathCount = 0;
        profile.AdsViewCount = 0;
        profile.AdsDay = ProfileService.Today;
    }

    private async Task WeeklyAsync(long characterId, long boundary)
    {
        await ResetLimitsAsync(characterId, boundary, [LimitWeekly]);
        await DropQuestsAsync(characterId, WeeklyQuestIds());
    }

    /// <summary>Progress rows of a kind last touched before the boundary.</summary>
    private async Task<List<ContentProgress>> StaleAsync(long characterId, string kind, long boundary)
    {
        var rows = await progress.ListAsync(characterId, kind);

        return rows.Where(row => row.Time < boundary).ToList();
    }

    /// <summary>Zero purchase counters of the given LimitCountTypes last counted before the boundary.</summary>
    private async Task ResetLimitsAsync(long characterId, long boundary, int[] limitTypes)
    {
        foreach (var kind in LimitKinds)
        {
            var counters = await progress.ListAsync(characterId, kind);
            var expired = counters.Where(counter =>
                limitTypes.Contains((int)counter.Value2) && counter.Time != 0 && counter.Time < boundary);

            foreach (var counter in expired)
            {
                counter.Value = 0;
                counter.Time = 0;
                ContentProgressService.Touch(counter);
            }
        }
    }

    /// <summary>Daily/weekly quests start over: their progress rows (any state) are removed.</summary>
    private async Task DropQuestsAsync(long characterId, HashSet<int> questIds)
    {
        if (questIds.Count == 0)
        {
            return;
        }

        var quests = await db.Quests.Where(quest => quest.CharacterId == characterId).ToListAsync();
        db.Quests.RemoveRange(quests.Where(quest => questIds.Contains(quest.QuestIndex)));
    }

    private HashSet<int> DailyQuestIds()
    {
        var dailyQuests = PositiveIds("QUESTDAILY_BASE", "QuestId");
        var homeworkQuests = PositiveIds("QUESTDAILY_HOMEWORK", "QuestDailyHomeworkId");

        return [.. dailyQuests, .. homeworkQuests];
    }

    private HashSet<int> WeeklyQuestIds() => [.. PositiveIds("QUESTWEEKLY_BASE", "QuestId")];

    private IEnumerable<int> PositiveIds(string table, string column)
    {
        return data.Table(table).Rows
            .Select(row => row.Int(column))
            .Where(id => id > 0);
    }

    /// <summary>Re-send the reset-affected login data (the protocol has no dedicated "day changed" packet).</summary>
    private async Task PushAsync(long characterId, PlayerEntity player)
    {
        var tickets = new GAME_CLIENT_DUNGEON_TICKET_INFO();
        tickets.DungeonTicketInfoList.AddRange(await dungeons.AllTicketsAsync(characterId));
        await SendAsync(player, PacketType.GameClientDungeonTicketInfo, tickets);

        var now = UnixTime.Now;
        var missionRows = await progress.ListAsync(characterId, GuildDailyKind);
        var missions = new GAME_CLIENT_GUILD_DAILY_MISSION_DATA();
        missions.GuildDailyMissionInfos.AddRange(missionRows
            .Where(mission => ContentProgressService.SameDay(mission.Time, now))
            .Select(mission => new _guild_daily_mission_info
            {
                Index = (int)mission.Key,
                Count = (int)mission.Value,
                State = (int)mission.Value2,
            }));
        await SendAsync(player, PacketType.GameClientGuildDailyMissionData, missions);

        var profile = await profiles.GetAsync(characterId);
        var energy = new _packet_s_character_energy_point_data { EnergyPoint = profile.EnergyPoint };
        await SendAsync(player, PacketType.GameClientCharacterEnergyPointData, energy);
    }

    private static async Task SendAsync(PlayerEntity player, PacketType id, IMessage message)
    {
        try
        {
            await player.Session.SendAsync((ushort)id, message.ToByteArray());
        }
        catch
        {
            // The peer went away; the next login sends the same data.
        }
    }
}
