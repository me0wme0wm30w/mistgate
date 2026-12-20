using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Mistgate.Domain.Guilds;
using Mistgate.Game.Guilds;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.GuildWars.Tournament;

/// <summary>
/// Guild tournament registration: applications (master / vice, a required development level, only while the application
/// phase runs; numbered in order), the saved skill setups, the tournament status and its number.
/// </summary>
public sealed class GuildTournamentEntryService(
    GuildService guilds,
    GuildDevelopService develop,
    GuildWarRegistry registry,
    ILogger<GuildTournamentEntryService> log)
{
    private const long SecondsPerWeek = 7L * 86400;

    public GameTables Data => guilds.Data;

    public CsvRow? Info => Data.Table("GUILD_TOURNAMENT_INFO").Rows.FirstOrDefault();

    private DbSet<GuildTournamentEntry> Entries => guilds.Db.Set<GuildTournamentEntry>();

    public int Info0(string column) => Info?.Int(column) ?? 0;

    public _guild_tournament_info TournamentInfo() => new()
    {
        GuildTournamentStatus = registry.StatusOf(GuildWarKind.Tournament, GuildTournamentService.SiteId),
        BattleStartTime = (ulong)registry.BattleStartOf(GuildWarKind.Tournament, GuildTournamentService.SiteId),
    };

    public Task<GuildTournamentEntry?> EntryAsync(long guildId) =>
        Entries.FirstOrDefaultAsync(entry => entry.GuildId == guildId);

    public Task<List<GuildTournamentEntry>> EntriesAsync() =>
        Entries.OrderBy(entry => entry.Num).ToListAsync();

    public bool IsTournamentSkill(int skillTid) =>
        Data.Table("GUILD_TOURNAMENT_SKILL").Find("SkillId", skillTid) is not null;

    public async Task<PacketError> ApplyAsync(Guild guild, GuildMember me)
    {
        if (me.Grade > GuildService.GradeVice)
        {
            return PacketError.GuildNotAuthority;
        }

        if (await EntryAsync(guild.Id) is not null)
        {
            return PacketError.None;
        }

        var phase = registry.Current(GuildWarKind.Tournament, GuildTournamentService.SiteId).Phase;
        if (phase != GuildWarPhase.Application)
        {
            return PacketError.GuildTournamentFailByInvalidReqInStatus;
        }

        if (!await MeetsDevelopRequirementAsync(guild))
        {
            return PacketError.GuildTournamentErrorApplicationGuildDevLevel;
        }

        var number = (await Entries.MaxAsync(entry => (int?)entry.Num) ?? 0) + 1;

        Entries.Add(new GuildTournamentEntry { GuildId = guild.Id, Num = number });
        await guilds.SaveAsync();

        log.LogInformation("tournament: guild {Guild} applied (#{Num})", guild.Name, number);

        return PacketError.None;
    }

    /// <summary>A new cycle's application: the previous entries go.</summary>
    public async Task<int> ClearAsync()
    {
        var previous = await Entries.ToListAsync();

        Entries.RemoveRange(previous);
        await guilds.SaveAsync();

        return previous.Count;
    }

    /// <summary>
    /// Save the guild's skill setup (registered guilds, master / vice, at most
    /// <see cref="GuildWarRules.MaxTournamentSkills"/> distinct slots of tournament skills).
    /// </summary>
    public async Task<PacketError> UpdateSkillsAsync(long? characterId, IReadOnlyList<_guild_tournament_skill_info> list)
    {
        if (await guilds.MineAsync(characterId) is not (var guild, var member))
        {
            return PacketError.GuildNotMember;
        }

        if (member.Grade > GuildService.GradeVice)
        {
            return PacketError.GuildNotAuthority;
        }

        if (await EntryAsync(guild.Id) is not { } entry)
        {
            return PacketError.GuildTournamentFailByInvalidReqOnlyMatchGuild;
        }

        if (!IsValidSkillSetup(list))
        {
            return PacketError.GuildTournamentInvalidSkillCount;
        }

        entry.Skills = GuildTournamentSkills.Format(list);
        await guilds.SaveAsync();

        return PacketError.None;
    }

    /// <summary>The guild's saved skill setup (empty when not registered).</summary>
    public async Task<(PacketError Error, List<_guild_tournament_skill_info> Skills)> SkillsAsync(long? characterId)
    {
        if (await guilds.MineAsync(characterId) is not (var guild, _))
        {
            return (PacketError.GuildNotMember, []);
        }

        var entry = await EntryAsync(guild.Id);

        return (PacketError.None, GuildTournamentSkills.Parse(entry?.Skills ?? ""));
    }

    /// <summary>Tournament number shown with results: cycles since the tournament's first week (operator runs = 0).</summary>
    public int TournamentNum(long cycle, bool forced)
    {
        if (forced || Info is not { } info)
        {
            return 0;
        }

        var anchor = registry.Schedule.Unix(GuildWarSchedule.Date(info["Contents_StartWeek"]));
        var period = SecondsPerWeek * Math.Max(1, info.Int("Contents_StartWeekInterval"));

        return (int)Math.Max(1, (cycle - anchor) / period + 1);
    }

    public int ScoreValue(int scoreId)
    {
        if (scoreId <= 0)
        {
            return 0;
        }

        return Data.Table("GUILD_TOURNAMENT_SCORE").Find("ScoreId", scoreId)?.Int("GetScoreValue") ?? 0;
    }

    private async Task<bool> MeetsDevelopRequirementAsync(Guild guild)
    {
        var devId = Info0("RequestValueGuildDevId");
        if (devId == 0)
        {
            return true;
        }

        var node = await develop.FindAsync(guild.Id, devId);

        return (node?.Level ?? 0) >= Info0("RequestValueGuildDevLevel");
    }

    private bool IsValidSkillSetup(IReadOnlyList<_guild_tournament_skill_info> skills)
    {
        if (skills.Count > GuildWarRules.MaxTournamentSkills)
        {
            return false;
        }

        if (skills.Any(skill => !IsTournamentSkill(skill.GuildTournamentSkillTid)))
        {
            return false;
        }

        var distinctSlots = skills.Select(skill => skill.SkillIndex).Distinct().Count();

        return distinctSlots == skills.Count;
    }
}
