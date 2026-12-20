using Microsoft.EntityFrameworkCore;
using Mistgate.Config;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Party;
using Mistgate.Game.World;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Bosses;

/// <summary>
/// Contribution to world / event bosses (monsters scheduled by EVENT_TIMELINE SpawnBossID): the damage every character
/// dealt to the boss (hits, damage over time and reflects alike), party members summed into one rank. A player sees the
/// boss being fought in its zone, else the final ranking of the last boss killed there until that result expires.
/// The ranking resets with the boss: a boss that leashes back home forgets its damage, a new spawn starts from zero.
/// Wire form: point = the rank's damage, total_point = everyone's damage on the boss, is_party = a party rank.
/// </summary>
public sealed class BossContributionService(
    WorldService world,
    PartyRegistry parties,
    WorldBossService schedule,
    BossContributionRegistry results,
    GameDbContext db,
    ServerConfig config)
{
    /// <summary>Bosses whose damage is ranked: boss-grade monsters that an event timeline schedules.</summary>
    public bool IsContributionBoss(MonsterEntity monster) =>
        monster.Template.IsBoss && schedule.IsEventBoss(monster.MonsterId);

    /// <summary>The live ranking of a boss from the damage it has taken.</summary>
    public async Task<BossStanding> RankAsync(MonsterEntity monster)
    {
        Dictionary<long, long> damageBy;
        lock (monster)
        {
            damageBy = new Dictionary<long, long>(monster.DamageBy);
        }

        var contributors = await ContributorsAsync(damageBy);
        var units = BossContributionRanking.Rank(contributors, PartyOf);

        return new BossStanding(monster.MonsterId, units);
    }

    /// <summary>The ranking the player sees: the boss fought in its zone now, else the last boss killed there.</summary>
    public async Task<BossStanding?> CurrentAsync(long characterId)
    {
        if (world.Find(characterId) is not { } player)
        {
            return null;
        }

        if (LiveBoss(player) is { } boss)
        {
            return await RankAsync(boss);
        }

        return LastResult(player)?.Standing;
    }

    /// <summary>The final ranking of the last boss killed in the player's zone, while it is viewable.</summary>
    public BossFightResult? LastResult(long characterId) =>
        world.Find(characterId) is { } player ? LastResult(player) : null;

    private BossFightResult? LastResult(PlayerEntity player) => results.Find(player.ZoneUid, DateTime.UtcNow);

    /// <summary>
    /// The boss being fought in the player's zone: one it has damaged first, else the one that took the most damage.
    /// </summary>
    private MonsterEntity? LiveBoss(PlayerEntity player)
    {
        if (world.ZoneOf(player) is not { } zone)
        {
            return null;
        }

        var fought = zone.Monsters.Values
            .Where(monster => !monster.Dead && !monster.Despawned && IsContributionBoss(monster))
            .Select(monster => (Monster: monster, Damage: DamageSnapshot(monster, player.CharacterId)))
            .Where(entry => entry.Damage.Total > 0)
            .ToList();

        return fought
            .OrderByDescending(entry => entry.Damage.Own > 0)
            .ThenByDescending(entry => entry.Damage.Total)
            .Select(entry => entry.Monster)
            .FirstOrDefault();
    }

    private static (long Own, long Total) DamageSnapshot(MonsterEntity monster, long characterId)
    {
        lock (monster)
        {
            return (monster.DamageBy.GetValueOrDefault(characterId), monster.DamageBy.Values.Sum());
        }
    }

    private long PartyOf(long characterId) => parties.Of(characterId)?.Uid ?? 0;

    /// <summary>Name, class and level of each damage dealer: online characters as they are, others as saved.</summary>
    private async Task<List<BossContributor>> ContributorsAsync(Dictionary<long, long> damageBy)
    {
        var offlineIds = damageBy.Keys.Where(characterId => world.Find(characterId) is null).ToList();

        var saved = offlineIds.Count == 0
            ? []
            : await db.Characters
                .Where(character => offlineIds.Contains(character.Id))
                .Select(character => new BossContributor(character.Id, character.Name, character.ClassId, character.Level, 0))
                .ToDictionaryAsync(character => character.CharacterId);

        return damageBy
            .Select(entry => Contributor(entry.Key, entry.Value, saved))
            .ToList();
    }

    private BossContributor Contributor(long characterId, long damage, Dictionary<long, BossContributor> saved)
    {
        if (world.Find(characterId) is { } player)
        {
            return new BossContributor(characterId, player.Name, player.ClassId, player.Level, damage);
        }

        if (saved.TryGetValue(characterId, out var offline))
        {
            return offline with { Damage = damage };
        }

        return new BossContributor(characterId, "", 0, 0, damage);
    }

    // ---- wire entries --------------------------------------------------------------------------------------------

    /// <summary>The ranks the lists show (BossContributionListSize).</summary>
    public IEnumerable<BossContributionUnit> Listed(BossStanding standing) =>
        standing.Units.Take(Math.Max(1, config.BossContributionListSize));

    /// <summary>One rank: its leading member stands for it, its damage summed.</summary>
    public static _user_contribute_info Entry(BossContributionUnit unit, long totalDamage) =>
        Entry(unit.Leader, unit.Rank, unit.IsParty, unit.Damage, totalDamage);

    /// <summary>One member of a rank with its own damage.</summary>
    public static _user_contribute_info Entry(BossContributor member, BossContributionUnit unit, long totalDamage) =>
        Entry(member, unit.Rank, unit.IsParty, member.Damage, totalDamage);

    /// <summary>The asking player's rank (its party's when it is in one); rank 0 and no points when it dealt none.</summary>
    public _user_contribute_info Own(BossStanding? standing, long characterId)
    {
        if (standing?.UnitOf(characterId) is { } unit)
        {
            return Entry(unit, standing.TotalDamage);
        }

        var player = world.Find(characterId);
        var self = new BossContributor(characterId, player?.Name ?? "", player?.ClassId ?? 0, player?.Level ?? 0, 0);

        return Entry(self, 0, false, 0, standing?.TotalDamage ?? 0);
    }

    private static _user_contribute_info Entry(BossContributor shown, int rank, bool isParty, long damage, long totalDamage) =>
        new()
        {
            Rank = (uint)rank,
            UserUid = (ulong)shown.CharacterId,
            Nickname = shown.Name,
            ClassId = shown.ClassId,
            Level = shown.Level,
            IsParty = isParty,
            Point = (uint)Math.Clamp(damage, 0, uint.MaxValue),
            TotalPoint = (ulong)Math.Max(0, totalDamage),
        };
}
