using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Guilds;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.Guilds;

/// <summary>
/// Guild development tree: donations raise a node's exp, a full node can start a timed level-up paid from guild funds,
/// and skill nodes can be activated for a limited time.
/// </summary>
public sealed class GuildDevelopService(GuildService guilds)
{
    public const int DevTypeSkill = 3;

    private const int UnlockConditionSlots = 4;
    private const int CostSlots = 4;
    private const int FullSuccessRate = 10000;

    private GameTables Data => guilds.Data;

    private DbSet<GuildDevelop> Set => guilds.Db.Set<GuildDevelop>();

    public CsvRow? Ui(int devId) => Data.Table("GUILD_DEV_UI").Find("DevId", devId);

    public CsvRow? LevelRow(int devId, int level) =>
        Data.Table("GUILD_DEV_LEVEL").Where("DevId", devId).FirstOrDefault(row => row.Int("Level") == level);

    public bool Exists(int devId) => Ui(devId) is not null || LevelRow(devId, 0) is not null;

    public bool IsMaxLevel(int devId, int level) => LevelRow(devId, level + 1) is null;

    public Task<GuildDevelop?> FindAsync(long guildId, int devId) =>
        Set.FirstOrDefaultAsync(develop => develop.GuildId == guildId && develop.DevId == devId);

    public async Task<GuildDevelop> GetAsync(long guildId, int devId)
    {
        var develop = await FindAsync(guildId, devId);
        if (develop is null)
        {
            develop = new GuildDevelop { GuildId = guildId, DevId = devId };
            Set.Add(develop);
        }

        return develop;
    }

    public Task<List<GuildDevelop>> AllAsync(long guildId) =>
        Set.Where(develop => develop.GuildId == guildId).ToListAsync();

    /// <summary>Whether <paramref name="devId"/> may be raised past <paramref name="level"/>.</summary>
    public bool IsUnlocked(Guild guild, int devId, int level, IReadOnlyCollection<GuildDevelop> all)
    {
        var unlock = Data.Table("GUILD_DEV_UNLOCK")
            .Where("DevId", devId)
            .Where(row => row.Int("DevLevel") <= level)
            .OrderByDescending(row => row.Int("DevLevel"))
            .FirstOrDefault();

        if (unlock is null)
        {
            return true;
        }

        if (guild.Level < unlock.Int("UnlockGuildLevel"))
        {
            return false;
        }

        for (var slot = 1; slot <= UnlockConditionSlots; slot++)
        {
            var neededDevId = unlock.Int($"Unlock{slot}_DevId");
            if (neededDevId == 0)
            {
                continue;
            }

            var currentLevel = all.FirstOrDefault(develop => develop.DevId == neededDevId)?.Level ?? 0;
            if (currentLevel < unlock.Int($"Unlock{slot}_DevLevel"))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Completes level-ups whose timer ran out (each has a success rate). Returns the nodes that changed.</summary>
    public List<(GuildDevelop Dev, bool Success)> Settle(IEnumerable<GuildDevelop> devs)
    {
        var now = UnixTime.Now;
        var changed = new List<(GuildDevelop, bool)>();
        var finished = devs.Where(develop => develop.LevelupEndAt > 0 && develop.LevelupEndAt <= now);

        foreach (var develop in finished)
        {
            var levelRow = LevelRow(develop.DevId, develop.Level);
            var successRate = levelRow?.Int("LevelUpSuccessRate") is > 0 and var rate ? rate : FullSuccessRate;

            develop.LevelupEndAt = 0;
            develop.LevelupMaxTime = 0;

            if (Random.Shared.Next(FullSuccessRate) < successRate)
            {
                develop.Level++;
                develop.Exp = 0;
                develop.SkillPoint += levelRow?.Int("DevPoint") ?? 0;
                changed.Add((develop, true));
            }
            else
            {
                develop.Exp = Math.Max(0, develop.Exp - (levelRow?.Int("LevelUpFailExpDown_Min") ?? 0));
                changed.Add((develop, false));
            }
        }

        return changed;
    }

    public guild_dev_simple_info Simple(Guild guild, int devId, IReadOnlyCollection<GuildDevelop> all)
    {
        var develop = all.FirstOrDefault(node => node.DevId == devId);
        var level = develop?.Level ?? 0;

        return new guild_dev_simple_info
        {
            Index = devId,
            Level = level,
            Exp = develop?.Exp ?? 0,
            IsLock = !IsUnlocked(guild, devId, level, all),
            IsSkillStart = develop is { SkillEndAt: > 0 } && develop.SkillEndAt > UnixTime.Now,
        };
    }

    /// <summary>Development nodes shown in one UI list.</summary>
    public IEnumerable<int> ListDevIds(int listId)
    {
        var rows = Data.Table("GUILD_DEV_UI").Rows;

        var inList = rows.Where(row => row.Int("ListId") == listId).ToList();
        if (inList.Count == 0)
        {
            inList = rows.Where(row => row.Int("ListType") == listId).ToList();
        }

        return inList.Select(row => row.Int("DevId")).Distinct();
    }

    public async Task<List<_guild_develop_group_level>> GroupLevelsAsync(long guildId)
    {
        var all = await AllAsync(guildId);

        int LevelOf(CsvRow row) => all.FirstOrDefault(develop => develop.DevId == row.Int("DevId"))?.Level ?? 0;

        return Data.Table("GUILD_DEV_UI").Rows
            .GroupBy(row => row.Int("ListId"))
            .Select(list => new _guild_develop_group_level
            {
                ListGroupIndex = list.Key,
                TotalLevel = list.Sum(LevelOf),
            })
            .ToList();
    }

    public async Task<List<_guild_develop_skill_info>> ActiveSkillsAsync(long guildId)
    {
        var now = UnixTime.Now;
        var active = await Set
            .Where(develop => develop.GuildId == guildId && develop.SkillEndAt > now)
            .ToListAsync();

        return active
            .Select(develop => new _guild_develop_skill_info
            {
                Index = (uint)develop.DevId,
                SkillRemainingTime = develop.SkillEndAt - now,
            })
            .ToList();
    }

    /// <summary>Guild cost columns "&lt;prefix&gt;1..4" + "&lt;valuePrefix&gt;1..4" of a level row.</summary>
    public static IEnumerable<(int Type, long Value)> Costs(CsvRow row, string idPrefix, string valuePrefix)
    {
        for (var slot = 1; slot <= CostSlots; slot++)
        {
            var type = row.Int($"{idPrefix}{slot}");
            if (type <= 0)
            {
                continue;
            }

            var value = row.Long($"{valuePrefix}{slot}");
            if (value > 0)
            {
                yield return (type, value);
            }
        }
    }

    /// <summary>Broadcast the nodes' new state to every online member.</summary>
    public async Task BroadcastLevelDataAsync(Guild guild, IEnumerable<GuildDevelop> devs)
    {
        var all = await AllAsync(guild.Id);

        var message = new WORLD_CLIENT_GUILD_DEVELOP_LEVEL_DATA();
        message.DevelopList.AddRange(devs.Select(develop => Simple(guild, develop.DevId, all)));

        await guilds.BroadcastAsync(guild.Id, PacketType.WorldClientGuildDevelopLevelData, message);
    }
}
