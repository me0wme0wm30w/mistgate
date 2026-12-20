using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Characters;
using Mistgate.Domain.PlayerKill;
using Mistgate.Game.Characters;
using Mistgate.Game.Costs;
using Mistgate.GameData;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.PlayerKill;

/// <summary>Player kill (PvP): PK mode (PK_MODE), PvP history, bounties (wanted list) and death penalties (DEATHPENALTY_EXP).</summary>
public sealed class PlayerKillService(
    GameDbContext db,
    GameTables data,
    ProfileService profiles,
    CharacterCostService costs,
    DeathPenaltyRulesRegistry penaltyRules,
    DeathDropRegistry drops,
    WantedRulesRegistry wantedRules)
{
    public const int HistoryPageSize = 20;
    public const int WantedPageSize = 20;

    private const int FullRate = 10000;
    private const int FreeRecovery = 0;
    private const int GeneralRecovery = 1;
    private const int AdvancedRecovery = 2;
    private const int ItemRecovery = 3;

    public bool ModeSelectable(int mode)
    {
        var row = data.Table("PK_MODE").Find("PkMode", mode);

        return row is not null && row.Int("HudSelectAble") > 0;
    }

    public async Task<int> SetModeAsync(long characterId, int mode)
    {
        if (!ModeSelectable(mode))
        {
            return (int)PacketError.PkCanNotSelectMode;
        }

        var profile = await profiles.GetAsync(characterId);
        profile.PlayerKillMode = mode;
        await profiles.SaveAsync();

        return 0;
    }

    public async Task<(List<_pk_history_info> Page, CharacterProfile Profile)> HistoryAsync(long characterId, int page)
    {
        var events = await db.Set<PlayerKillHistory>()
            .AsNoTracking()
            .Where(h => h.CharacterId == characterId)
            .OrderByDescending(h => h.At)
            .Skip(Math.Max(0, page) * HistoryPageSize)
            .Take(HistoryPageSize)
            .ToListAsync();

        var views = events.Select(HistoryView).ToList();
        var profile = await profiles.GetAsync(characterId);

        return (views, profile);
    }

    /// <summary>Find the history event a client refers to by (event_time, opponent uid).</summary>
    public async Task<PlayerKillHistory?> EventAsync(long characterId, ulong eventTime, ulong opponent)
    {
        var events = await db.Set<PlayerKillHistory>()
            .AsNoTracking()
            .Where(h => h.CharacterId == characterId && h.OpponentId == (long)opponent)
            .ToListAsync();

        var exact = events.FirstOrDefault(h => UnixSeconds(h.At) == eventTime);

        return exact ?? events.MaxBy(h => h.At);
    }

    public async Task<List<_pk_wanted_info>> WantedAsync(int page, long? registrant = null)
    {
        var now = DateTime.UtcNow;

        var query = db.Set<PlayerKillWanted>().AsNoTracking().Where(w => w.EndsAt > now);
        if (registrant is { } registrantId)
        {
            query = query.Where(w => w.RegistrantId == registrantId);
        }

        var bounties = await query.ToListAsync();
        var pageOfTargets = bounties
            .GroupBy(w => w.TargetId)
            .OrderByDescending(target => target.Sum(w => w.Prize))
            .Skip(Math.Max(0, page) * WantedPageSize)
            .Take(WantedPageSize)
            .ToList();

        var targetIds = pageOfTargets.Select(target => target.Key).ToList();
        var characters = await db.Characters
            .AsNoTracking()
            .Where(c => targetIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id);

        var alignments = await db.Set<CharacterProfile>()
            .AsNoTracking()
            .Where(profile => targetIds.Contains(profile.CharacterId))
            .ToDictionaryAsync(profile => profile.CharacterId, profile => profile.AlignmentPoints);

        return pageOfTargets
            .Where(target => characters.ContainsKey(target.Key))
            .Select(target => WantedView(
                characters[target.Key],
                target,
                wantedRules.FamePointsAt(alignments.GetValueOrDefault(target.Key))))
            .ToList();
    }

    /// <summary>Unrecovered, unexpired death penalties, newest first.</summary>
    public Task<List<DeathPenalty>> PenaltiesAsync(long characterId)
    {
        var since = DateTime.UtcNow - penaltyRules.Lifetime;

        return db.Set<DeathPenalty>()
            .Where(d => d.CharacterId == characterId && !d.Recovered && d.CreatedAt > since)
            .OrderByDescending(d => d.CreatedAt)
            .ThenByDescending(d => d.Id)
            .ToListAsync();
    }

    /// <summary>
    /// GAME_CLIENT_DEATH_PENALTY_INFO: drop object pickups (of others' drops) and free experience recoveries used in their
    /// current windows, with their limits.
    /// </summary>
    public async Task<GAME_CLIENT_DEATH_PENALTY_INFO> InfoAsync(long characterId, int level)
    {
        var now = DateTime.UtcNow;

        return new GAME_CLIENT_DEATH_PENALTY_INFO
        {
            StealGetobjectLimitCount = drops.PickupsOf(characterId, now),
            StealGetobjectLimitMaxCount = penaltyRules.PickupLimit,
            ExpFreeRecoveryCount = await FreeRecoveriesAsync(characterId, now),
            ExpFreeRecoveryMaxcount = penaltyRules.FreeRecoveryLimit(level),
        };
    }

    public death_penalty_info View(DeathPenalty penalty, int worldId)
    {
        return new death_penalty_info
        {
            DeathPenaltyUid = (ulong)penalty.Id,
            PenaltyType = penalty.PenaltyType,
            StageId = (uint)penalty.StageId,
            X = penalty.X,
            Y = penalty.Y,
            Z = penalty.Z,
            Exp = penalty.Exp,
            StartDate = new DateTimeOffset(penalty.CreatedAt, TimeSpan.Zero).ToUnixTimeSeconds(),
            EndDate = new DateTimeOffset(penalty.CreatedAt + penaltyRules.Lifetime, TimeSpan.Zero).ToUnixTimeSeconds(),
            Level = penalty.Level,
            WorldId = worldId,
        };
    }

    public async Task<bool> DeletePenaltyAsync(long characterId, long penaltyId)
    {
        var penalty = await db.Set<DeathPenalty>()
            .FirstOrDefaultAsync(d => d.Id == penaltyId && d.CharacterId == characterId);

        if (penalty is null)
        {
            return false;
        }

        db.Set<DeathPenalty>().Remove(penalty);
        await db.SaveChangesAsync();

        return true;
    }

    /// <summary>
    /// Recover the lost experience of an unrecovered, unexpired penalty. recovery_type: 0 free (FreeRecovery_EXPRate),
    /// 1 general (cost), 2 advanced (cost), 3 item; any other type is refused. Rates are per 10000.
    /// </summary>
    public async Task<DeathPenaltyRecovery> RecoverAsync(long characterId, long penaltyId, int type)
    {
        if (type is < FreeRecovery or > ItemRecovery)
        {
            return new((int)PacketError.DeathPenaltyNotExistData, 0, [], []);
        }

        var since = DateTime.UtcNow - penaltyRules.Lifetime;
        var penalty = await db.Set<DeathPenalty>()
            .FirstOrDefaultAsync(d => d.Id == penaltyId && d.CharacterId == characterId && !d.Recovered && d.CreatedAt > since);
        var character = await db.Characters.FirstOrDefaultAsync(c => c.Id == characterId);

        if (penalty is null || character is null)
        {
            return new((int)PacketError.DeathPenaltyNotExistData, 0, [], []);
        }

        var row = penaltyRules.ExpRow(penalty.Level);
        var now = DateTime.UtcNow;

        if (type == FreeRecovery && await FreeRecoveriesAsync(characterId, now) >= penaltyRules.FreeRecoveryLimit(penalty.Level))
        {
            return new((int)PacketError.DeathPenaltyFreeRecoveryLimit, 0, [], []);
        }

        var deleted = new List<_stack_item_info>();
        var paid = new List<_cost_info>();

        var (paidOk, rate) = await PayRecoveryAsync(characterId, row, type, deleted, paid);
        if (!paidOk)
        {
            return new((int)PacketError.CommonSmallCostValue, 0, [], []);
        }

        var recovered = penalty.Exp * Math.Clamp(rate, 0, FullRate) / FullRate;
        character.Exp += recovered;
        penalty.Recovered = true;
        penalty.RecoveredAt = now;
        penalty.RecoveryType = type;
        await db.SaveChangesAsync();

        var usedCosts = paid
            .Select(cost => new _used_cost_info { CostType = cost.CostSubType, CurrentValue = cost.CurrentValue })
            .ToList();

        return new(0, recovered, usedCosts, deleted);
    }

    private Task<int> FreeRecoveriesAsync(long characterId, DateTime now)
    {
        var since = now - penaltyRules.FreeRecoveryWindow;

        return db.Set<DeathPenalty>().CountAsync(d =>
            d.CharacterId == characterId && d.Recovered && d.RecoveryType == FreeRecovery && d.RecoveredAt > since);
    }

    private static ulong UnixSeconds(DateTime at) => (ulong)new DateTimeOffset(at, TimeSpan.Zero).ToUnixTimeSeconds();

    private static _pk_history_info HistoryView(PlayerKillHistory history)
    {
        var time = UnixSeconds(history.At);

        return new _pk_history_info
        {
            EventTime = time,
            EventTimepoint = time,
            Result = history.Won,
            Isaggressor = history.IsAggressor,
            CharacterUid = (ulong)history.OpponentId,
            Class = history.OpponentClass,
            Nickname = history.OpponentName,
            Combatpoint = history.OpponentCombatPoint,
        };
    }

    /// <summary>
    /// One wanted target: every live bounty on it summed, shown under its oldest bounty's uid and prize type, with the
    /// reputation points its defeat earns.
    /// </summary>
    private static _pk_wanted_info WantedView(Character target, IGrouping<long, PlayerKillWanted> bounties, long famePoints)
    {
        var first = bounties.OrderBy(w => w.CreatedAt).First();

        return new _pk_wanted_info
        {
            WantedUid = (ulong)first.Id,
            CharacterUid = (ulong)target.Id,
            Nickname = target.Name,
            Class = target.ClassId,
            Combatpoint = target.CombatPoint,
            CumulativeCount = bounties.Count(),
            PrizeType = first.PrizeType,
            Prize = bounties.Sum(w => w.Prize),
            FramPoint = famePoints,
            WantedEndTime = new DateTimeOffset(bounties.Max(w => w.EndsAt), TimeSpan.Zero).ToUnixTimeSeconds(),
        };
    }

    /// <summary>Pays the chosen recovery and returns whether it was paid and its experience rate (per 10000).</summary>
    private async Task<(bool Paid, int Rate)> PayRecoveryAsync(
        long characterId,
        CsvRow? row,
        int type,
        List<_stack_item_info> deleted,
        List<_cost_info> paid)
    {
        switch (type)
        {
            case FreeRecovery:
                return (true, row?.Int("FreeRecovery_EXPRate") ?? FullRate);
            case GeneralRecovery:
            {
                var cost = (row?.Int("GeneralRecovery_CostType") ?? 0, row?.Long("GeneralRecovery_CostCnt") ?? 0);
                var rate = row?.Int("GeneralRecovery_EXPRate") ?? FullRate;
                return (await costs.TryPayAsync(characterId, [], [cost], deleted, paid), rate);
            }
            case AdvancedRecovery:
            {
                var cost = (row?.Int("AdvancedRecovery_CostType") ?? 0, row?.Long("AdvancedRecovery_CostCnt") ?? 0);
                var rate = row?.Int("AdvancedRecovery_EXPRate") ?? FullRate;
                return (await costs.TryPayAsync(characterId, [], [cost], deleted, paid), rate);
            }
            case ItemRecovery:
            {
                var item = (row?.Int("ItemRecovery_ItemUseId") ?? 0, row?.Int("ItemRecovery_ItemCnt") ?? 0);
                return (await costs.TryPayAsync(characterId, [item], deleted), FullRate);
            }
            default:
                return (false, 0);
        }
    }
}
