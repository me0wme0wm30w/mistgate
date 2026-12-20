using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Google.Protobuf;
using Mistgate.Domain.Characters;
using Mistgate.Domain.Guilds;
using Mistgate.Game.World;
using Mistgate.GameData;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Guilds;

/// <summary>
/// Guild core: lookups, GUILD_INFO / GUILD_LEVEL limits, permissions, guild funds, exp, history and notifications to online
/// members. Lifecycle (create / join / leave / disband) is GuildLifecycleService, wire views GuildViewService.
/// Changes are tracked on the scoped DbContext; call <see cref="SaveAsync"/> once per handler.
/// </summary>
public sealed class GuildService(GameDbContext db, GameTables data, WorldService world, ILogger<GuildService> log)
{
    public const int GradeMaster = 1;
    public const int GradeVice = 2;
    public const int GradeMember = 4;

    // GUILD_HISTORY ids used by the server.
    public const int HistoryCreate = 10001;
    public const int HistoryJoin = 10002;
    public const int HistoryLeave = 10003;
    public const int HistoryKick = 10004;
    public const int HistoryGrade = 10005;
    public const int HistoryMaster = 10006;
    public const int HistoryLevelUp = 10007;
    public const int HistoryDonation = 20001;
    public const int HistoryCostGive = 30001;
    public const int HistoryCostExchange = 30002;

    /// <summary>guild_join_type value meaning "join without approval".</summary>
    public const int JoinTypeFree = 1;
    public const int MaxApplicationsPerUser = 5;
    public const int PageSize = 10;

    private const int DefaultMaxMembers = 20;
    private const int HistoryGroupDivisor = 10000;

    private GuildMessenger Messenger => new(world, log);

    private readonly HashSet<long> _fundsToShow = [];

    private GuildFunds Funds => new(db);

    public GameDbContext Db => db;

    public GameTables Data => data;

    public WorldService World => world;

    public CsvRow? InfoRow => data.Table("GUILD_INFO").Rows.FirstOrDefault();

    public IReadOnlyList<CsvRow> AuthorityRows => data.Table("GUILD_AUTHORITY").Rows;

    public static uint ErrorResult(PacketError error) => (uint)error;

    public static int ErrorCode(PacketError error) => (int)error;

    public int Info(string column, int fallback = 0)
    {
        var value = InfoRow?.Int(column) ?? 0;

        return value != 0 ? value : fallback;
    }

    public int MaxMembers(int level) =>
        LevelRow(level, "MaxMember")?.Int("MaxMember") ?? Info("GuildCreationMembers", DefaultMaxMembers);

    public int MaxGrade2(int level) =>
        LevelRow(level, "MaxGrade2MemberCount")?.Int("MaxGrade2MemberCount") ?? 1;

    public int MaxAlliance(int level) =>
        LevelRow(level, "MaxAlliance")?.Int("MaxAlliance") ?? Info("GuildAllianceCount", 1);

    public int MaxDeclaration(int level) =>
        LevelRow(level, "MaxDeclaration")?.Int("MaxDeclaration") ?? Info("GuildEnemyCount", 1);

    public long ReqExp(int level) => data.Table("GUILD_LEVEL").Find("Level", level)?.Long("ReqExp") ?? 0;

    public Task<GuildMember?> MemberAsync(long characterId) =>
        db.Set<GuildMember>().FirstOrDefaultAsync(member => member.CharacterId == characterId);

    public Task<Guild?> FindAsync(long guildId) =>
        db.Set<Guild>().FirstOrDefaultAsync(guild => guild.Id == guildId);

    /// <summary>The caller's guild and membership, or null when not in a guild.</summary>
    public async Task<(Guild Guild, GuildMember Member)?> MineAsync(long? characterId)
    {
        if (characterId is not { } id)
        {
            return null;
        }

        var member = await MemberAsync(id);
        if (member is null)
        {
            return null;
        }

        var guild = await FindAsync(member.GuildId);

        return guild is null ? null : (guild, member);
    }

    public Task<List<GuildMember>> MembersAsync(long guildId) =>
        db.Set<GuildMember>().Where(member => member.GuildId == guildId).ToListAsync();

    public Task<int> MemberCountAsync(long guildId) =>
        db.Set<GuildMember>().CountAsync(member => member.GuildId == guildId);

    public Task<Character?> CharacterAsync(long id) =>
        db.Set<Character>().FirstOrDefaultAsync(character => character.Id == id && character.DeletedAt == null);

    public Task<Character?> CharacterByNameAsync(string name) =>
        db.Set<Character>().FirstOrDefaultAsync(character => character.Name == name && character.DeletedAt == null);

    public async Task<Dictionary<long, Character>> CharactersAsync(IEnumerable<long> ids)
    {
        var distinctIds = ids.Distinct().ToList();

        return await db.Set<Character>()
            .Where(character => distinctIds.Contains(character.Id))
            .ToDictionaryAsync(character => character.Id);
    }

    public async Task<long> TotalCombatPointAsync(long guildId)
    {
        var memberIds = db.Set<GuildMember>()
            .Where(member => member.GuildId == guildId)
            .Select(member => member.CharacterId);

        return await db.Set<Character>()
            .Where(character => memberIds.Contains(character.Id))
            .SumAsync(character => (long)character.CombatPoint);
    }

    /// <summary>1-based ranking among the clans of the same world, by level, then exp.</summary>
    public async Task<int> RankAsync(Guild guild)
    {
        var clansAhead = await db.Set<Guild>().CountAsync(other =>
            other.WorldId == guild.WorldId
            && (other.Level > guild.Level
                || (other.Level == guild.Level && other.Exp > guild.Exp)
                || (other.Level == guild.Level && other.Exp == guild.Exp && other.Id < guild.Id)));

        return 1 + clansAhead;
    }

    public bool IsOnline(long characterId) => world.Find(characterId) is not null;

    public static void SetOverrides(GuildMember member, IEnumerable<_guild_member_authority> list)
    {
        member.Authorities = GuildAuthorityOverrides.Apply(member.Authorities, list);
    }

    public bool HasAuthority(GuildMember member, int authorityId)
    {
        if (member.Grade == GradeMaster)
        {
            return true;
        }

        var overrides = GuildAuthorityOverrides.Parse(member.Authorities);

        return overrides.TryGetValue(authorityId, out var granted) ? granted : member.Grade <= GradeVice;
    }

    public List<_guild_member_authority> Authorities(GuildMember member)
    {
        return AuthorityRows
            .Select(row => new _guild_member_authority
            {
                AuthorityType = (uint)row.Int("AuthorityId"),
                AuthorityValue = HasAuthority(member, row.Int("AuthorityId")),
            })
            .ToList();
    }

    /// <summary>Category check against GUILD_AUTHORITY flags: "Can_Member", "Can_Inventory", "Can_Diplomacy", "Can_War".</summary>
    public bool Can(GuildMember member, string category)
    {
        if (member.Grade == GradeMaster)
        {
            return true;
        }

        return AuthorityRows
            .Where(row => row.Int(category) > 0)
            .Any(row => HasAuthority(member, row.Int("AuthorityId")));
    }

    public static _guild_name_ui_info NameUi(Guild guild)
    {
        return new _guild_name_ui_info
        {
            GuildUid = (ulong)guild.Id,
            GuildName = guild.Name,
            GuildMark = (uint)guild.Mark,
            GuildMarkEdge = (uint)guild.MarkEdge,
            WorldId = (uint)guild.WorldId,
        };
    }

    public static _guild_simple_info Simple(Guild? guild)
    {
        if (guild is null)
        {
            return new _guild_simple_info();
        }

        return new _guild_simple_info
        {
            GuildUid = (ulong)guild.Id,
            GuildName = guild.Name,
            MasterName = guild.MasterName,
            GuildMark = (uint)guild.Mark,
            GuildMarkEdge = (uint)guild.MarkEdge,
        };
    }

    /// <summary>Send to a member if online (on another node of a cluster: through the cluster bus).</summary>
    public async Task SendAsync(long characterId, PacketType id, IMessage message)
    {
        if (world.Find(characterId) is not { } player)
        {
            await world.Delivery.ForwardAsync(characterId, id, message);
            return;
        }

        await Messenger.SendHereAsync(player, id, message);
    }

    /// <summary>Send to every online member of a guild (optionally skipping one); members on other nodes in one cluster fan-out.</summary>
    public async Task BroadcastAsync(long guildId, PacketType id, IMessage message, long except = 0)
    {
        var memberIds = await db.Set<GuildMember>()
            .Where(member => member.GuildId == guildId && member.CharacterId != except)
            .Select(member => member.CharacterId)
            .ToListAsync();

        var elsewhere = new List<long>();

        foreach (var memberId in memberIds)
        {
            if (world.Find(memberId) is { } player)
            {
                await Messenger.SendHereAsync(player, id, message);
            }
            else
            {
                elsewhere.Add(memberId);
            }
        }

        await world.Delivery.FanOutAsync(elsewhere, id, message);
    }

    /// <summary>Send to online members that hold a GUILD_AUTHORITY category (e.g. join managers).</summary>
    public async Task BroadcastToManagersAsync(long guildId, string category, PacketType id, IMessage message)
    {
        var managers = (await MembersAsync(guildId)).Where(member => Can(member, category));

        foreach (var manager in managers)
        {
            await SendAsync(manager.CharacterId, id, message);
        }
    }

    /// <summary>Send to a player and everyone who can see them (field broadcast).</summary>
    public async Task FieldBroadcastAsync(long characterId, PacketType id, IMessage message)
    {
        if (world.Find(characterId) is not { } player)
        {
            return;
        }

        await Messenger.SendToObserversAsync(player, id, message);
    }

    public Task<GuildCurrency> CurrencyAsync(long guildId, int costType) => Funds.CurrencyAsync(guildId, costType);

    /// <summary>
    /// Add (negative = spend) guild funds; once the change is saved, every member online sees the new balances
    /// (GAME_CLIENT_GUILD_COST), once per guild per save. Null when the balance would go negative.
    /// </summary>
    public async Task<_cost_info?> AddCurrencyAsync(long guildId, int costType, long amount)
    {
        var balance = await Funds.AddAsync(guildId, costType, amount);
        if (balance is not null && amount != 0 && _fundsToShow.Add(guildId))
        {
            db.AfterNextSave(() => ShowFundsAsync(guildId));
        }

        return balance;
    }

    public Task<List<_cost_info>> CurrenciesAsync(long guildId) => Funds.ListAsync(guildId);

    public void History(
        long guildId,
        int historyIndex,
        long memberId = 0,
        string text = "",
        long number = 0,
        int costType = 0,
        long costValue = 0)
    {
        var row = data.Table("GUILD_HISTORY").Find("HistoryId", historyIndex);

        db.Set<GuildHistory>().Add(new GuildHistory
        {
            GuildId = guildId,
            HistoryIndex = historyIndex,
            HistoryGroup = row?.Int("HistoryGroup") ?? historyIndex / HistoryGroupDivisor,
            HistorySubGroup = row?.Int("HistorySubGroup") ?? 0,
            MemberId = memberId,
            Text = text,
            Num = number,
            CostType = costType,
            CostValue = costValue,
        });
    }

    /// <summary>Adds guild exp, levelling up per GUILD_LEVEL.ReqExp and broadcasting level-ups.</summary>
    public async Task AddExpAsync(Guild guild, long exp)
    {
        if (exp <= 0)
        {
            return;
        }

        guild.Exp += exp;

        var leveledUp = false;
        while (CanLevelUp(guild, out var requiredExp))
        {
            guild.Exp -= requiredExp;
            guild.Level++;
            leveledUp = true;
            History(guild.Id, HistoryLevelUp, 0, "", guild.Level);
        }

        if (leveledUp)
        {
            var broadcast = new GAME_CLIENT_GUILD_LEVELUP_BROADCAST
            {
                GuildUid = (ulong)guild.Id,
                GuildLevel = guild.Level,
                GuildExp = (ulong)guild.Exp,
            };

            await BroadcastAsync(guild.Id, PacketType.GameClientGuildLevelupBroadcast, broadcast);
        }
    }

    public Task SaveAsync() => db.SaveChangesAsync();

    /// <summary>The highest GUILD_LEVEL row at or below <paramref name="level"/> that sets <paramref name="nonZeroColumn"/>.</summary>
    private async Task ShowFundsAsync(long guildId)
    {
        _fundsToShow.Remove(guildId);

        var funds = new GAME_CLIENT_GUILD_COST();
        funds.GuildCostInfo.AddRange(await CurrenciesAsync(guildId));
        await BroadcastAsync(guildId, PacketType.GameClientGuildCost, funds);
    }

    private CsvRow? LevelRow(int level, string nonZeroColumn) =>
        data.Table("GUILD_LEVEL").Rows
            .Where(row => row.Int("Level") <= level && row.Int(nonZeroColumn) > 0)
            .OrderByDescending(row => row.Int("Level"))
            .FirstOrDefault();

    private bool CanLevelUp(Guild guild, out long requiredExp)
    {
        requiredExp = ReqExp(guild.Level);

        return requiredExp > 0
            && guild.Exp >= requiredExp
            && data.Table("GUILD_LEVEL").Find("Level", guild.Level + 1) is not null;
    }
}
