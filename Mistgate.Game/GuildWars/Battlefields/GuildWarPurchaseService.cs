using Mistgate.Game.Combat.Spawning;
using Mistgate.Game.Guilds;
using Mistgate.GameData;

namespace Mistgate.Game.GuildWars.Battlefields;

/// <summary>
/// Buying a war monster (siege weapons, plunder traps) with guild funds. A bought monster appears after its production
/// time and can be bought again only after a cooldown once destroyed. Callers map <see cref="GuildWarPurchaseError"/> to
/// their war's PacketError.
/// </summary>
public sealed class GuildWarPurchaseService(GuildService guilds, GuildDevelopService develop)
{
    private const int CostColumns = 4;

    public async Task<GuildWarPurchase> BuyAsync(
        GuildWarBattle battle,
        long guildId,
        int monsterTid,
        int camp,
        MonsterSpawnPoint? slot)
    {
        var monster = guilds.Data.Table("GUILD_WAR_MONSTER").Find("MonsterId", monsterTid);
        if (monster is null || slot is null)
        {
            return new(GuildWarPurchaseError.InvalidRequest, 0);
        }

        var now = UnixTime.Now;
        var cooldown = monster.Int("ReproductionCoolTime");
        var productionTime = monster.Int("ProductionTime");

        var existing = battle.Objectives
            .FirstOrDefault(o => o.MonsterId == monsterTid && o.Role == GuildWarObjectiveRole.Weapon);

        var blocked = BlockedPurchase(existing, now, cooldown);
        if (blocked is not null)
        {
            return blocked;
        }

        if (now + productionTime >= battle.EndsAt)
        {
            return new(GuildWarPurchaseError.BattleEnding, 0);
        }

        var requiredDevelopment = monster.Int("SiegeWeaponGuildDevId");
        if (requiredDevelopment > 0 && await develop.FindAsync(guildId, requiredDevelopment) is null)
        {
            return new(GuildWarPurchaseError.InvalidRequest, 0);
        }

        if (!await PayAsync(guildId, monster))
        {
            return new(GuildWarPurchaseError.NotEnoughMoney, 0);
        }

        var objective = existing ?? AddObjective(battle, monsterTid, camp, slot);
        objective.OwnerGuildId = guildId;
        objective.RespawnAt = now + Math.Max(1, productionTime);

        return new(GuildWarPurchaseError.None, cooldown, objective);
    }

    private static GuildWarObjective AddObjective(GuildWarBattle battle, int monsterTid, int camp, MonsterSpawnPoint slot)
    {
        var objective = new GuildWarObjective
        {
            Role = GuildWarObjectiveRole.Weapon,
            MonsterId = monsterTid,
            Camp = camp,
            Spawn = slot,
        };

        lock (battle.Sync)
        {
            battle.Objectives.Add(objective);
        }

        return objective;
    }

    /// <summary>The weapon still stands, is being produced or is cooling down after it was destroyed; null when buyable.</summary>
    private static GuildWarPurchase? BlockedPurchase(GuildWarObjective? existing, long now, int cooldown)
    {
        if (existing is { Destroyed: false, MonsterUid: not 0 })
        {
            return new(GuildWarPurchaseError.AlreadyExists, 0);
        }

        if (existing is { RespawnAt: > 0 } && existing.RespawnAt > now)
        {
            return new(GuildWarPurchaseError.Processing, (int)(existing.RespawnAt - now));
        }

        if (existing is { Destroyed: true } && existing.OwnedSince + cooldown > now)
        {
            return new(GuildWarPurchaseError.Cooldown, (int)(existing.OwnedSince + cooldown - now));
        }

        return null;
    }

    private async Task<bool> PayAsync(long guildId, CsvRow monster)
    {
        var costs = Enumerable.Range(1, CostColumns)
            .Select(column => (
                Id: monster.Int($"SiegeWeaponReqMoneyId0{column}"),
                Count: monster.Long($"SiegeWeaponReqMoneyCnt0{column}")))
            .Where(cost => cost.Id > 0 && cost.Count > 0)
            .ToList();

        foreach (var (moneyId, count) in costs)
        {
            var balance = await guilds.CurrencyAsync(guildId, moneyId);
            if (balance.Amount < count)
            {
                return false;
            }
        }

        foreach (var (moneyId, count) in costs)
        {
            await guilds.AddCurrencyAsync(guildId, moneyId, -count);
        }

        await guilds.SaveAsync();

        return true;
    }
}
