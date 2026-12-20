using Microsoft.EntityFrameworkCore;
using Mistgate.Config;
using Mistgate.Domain.Guilds;
using Mistgate.Game.Bosses;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Mail;
using Mistgate.Game.Rewards;
using Mistgate.Game.World;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Guilds.Coop;

/// <summary>
/// Guild coop bosses. Every completed mission group gives the guild one summon of that group's boss. A member with the
/// "Summon Cooperation Boss" authority uses the group's summon object (OBJECT of the group's ObjectId, standing at the
/// group's marker on its stage): the guild must have an unused summon of a group whose object it is and no boss of its
/// own up. The boss appears at the marker (history 30013). When it dies every guild member is mailed the group's guild
/// reward (Guild_MailPresetId) and the member who dealt it the most damage the MVP reward (MVP_MailPresetId), ranked like
/// world bosses (history 30014). A boss not killed within <see cref="ServerConfig.GuildCoopBossMinutes"/> leaves
/// (history 30015). Summon counts changing are announced to the guild like any coop mission change.
/// </summary>
public sealed class GuildCoopBossService(
    GameDbContext db,
    GuildService guilds,
    GuildCoopMissionService coop,
    GuildCoopMissionRegistry registry,
    GuildCoopBossRegistry fights,
    MonsterAiRegistry monsters,
    MailService mail,
    ServerConfig config)
{
    /// <summary>GUILD_AUTHORITY "Summon Cooperation Boss".</summary>
    public const int SummonAuthority = 59;

    public const int HistorySummoned = 30013;
    public const int HistoryDefeated = 30014;
    public const int HistoryLeft = 30015;

    private DbSet<GuildCoopGroupClear> Clears => db.Set<GuildCoopGroupClear>();

    public bool IsSummonObject(int objectId) => registry.IsSummonObject(objectId);

    /// <summary>Why the player may not use the summon object now; null when it may.</summary>
    public async Task<PacketError?> CheckSummonAsync(PlayerEntity player, Zone zone, int objectId)
    {
        if (await guilds.MineAsync(player.CharacterId) is not (var guild, var member))
        {
            return PacketError.GuildCoopMissionObjectErrorNotGuildMember;
        }

        if (!guilds.HasAuthority(member, SummonAuthority))
        {
            return PacketError.GuildCoopMissionObjectErrorMemberAuthorityNotExist;
        }

        if (await coop.StateAsync(guild.Id) is null)
        {
            return PacketError.GuildCoopMissionObjectErrorGuildDevLevel;
        }

        if (fights.OfGuild(guild.Id) is not null)
        {
            return PacketError.GuildCoopMissionObjectAlreadyMonsterSpawned;
        }

        return await SummonableAsync(guild.Id, zone.StageId, objectId) is null
            ? PacketError.GuildCoopMissionObjectNotExistBossCount
            : null;
    }

    /// <summary>The summon object was used: spend one summon and bring the boss. Null on success, else why not.</summary>
    public async Task<PacketError?> SummonAsync(PlayerEntity player, Zone zone, int objectId)
    {
        if (await CheckSummonAsync(player, zone, objectId) is { } refusal)
        {
            return refusal;
        }

        var guildId = (await guilds.MemberAsync(player.CharacterId))!.GuildId;
        var boss = (await SummonableAsync(guildId, zone.StageId, objectId))!;

        var spent = await Clears
            .Where(clear => clear.GuildId == guildId && clear.GroupId == boss.GroupId && clear.SummonCount > 0)
            .ExecuteUpdateAsync(setters => setters.SetProperty(clear => clear.SummonCount, clear => clear.SummonCount - 1));
        if (spent == 0)
        {
            return PacketError.GuildCoopMissionObjectNotExistBossCount;
        }

        if (await monsters.SpawnAsync(zone, boss.SpawnPoint(zone.StageId)) is not { } monster)
        {
            await Clears
                .Where(clear => clear.GuildId == guildId && clear.GroupId == boss.GroupId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(clear => clear.SummonCount, clear => clear.SummonCount + 1));
            return PacketError.GuildCoopMissionObjectNotExistBossCount;
        }

        var leavesAt = DateTime.UtcNow.AddMinutes(Math.Max(1, config.GuildCoopBossMinutes));
        fights.Add(new CoopBossFight { GuildId = guildId, Boss = boss, Zone = zone, Monster = monster, LeavesAt = leavesAt });

        guilds.History(guildId, HistorySummoned, player.CharacterId, player.Name, zone.StageId, 0, boss.BossId);
        await guilds.SaveAsync();
        await coop.NotifyChangedAsync(guildId);

        return null;
    }

    /// <summary>A monster died: when it is a summoned coop boss, mail the guild and MVP rewards.</summary>
    public async Task OnMonsterKilledAsync(MonsterEntity monster)
    {
        if (fights.Of(monster.Uid) is not { Ended: false } fight)
        {
            return;
        }

        fight.Ended = true;

        var members = await guilds.MembersAsync(fight.GuildId);
        var mvp = await MvpAsync(monster, members.Select(member => member.CharacterId).ToHashSet());

        foreach (var member in members)
        {
            await MailRewardsAsync(member.CharacterId, fight.Boss.GuildMailPresetId, fight.Boss.GuildRewards);
        }

        if (mvp is not null)
        {
            await MailRewardsAsync(mvp.CharacterId, fight.Boss.MvpMailPresetId, fight.Boss.MvpRewards);
        }

        guilds.History(fight.GuildId, HistoryDefeated, mvp?.CharacterId ?? 0, mvp?.Name ?? "", fight.Boss.BossId);
        await guilds.SaveAsync();
        await coop.NotifyChangedAsync(fight.GuildId);
    }

    /// <summary>The boss's time is up: it leaves unbeaten.</summary>
    public async Task LeaveAsync(CoopBossFight fight)
    {
        if (fight.Ended)
        {
            return;
        }

        fight.Ended = true;
        await monsters.DespawnAsync(fight.Zone, fight.Monster.Uid);

        guilds.History(fight.GuildId, HistoryLeft, 0, "", fight.Boss.BossId);
        await guilds.SaveAsync();
        await coop.NotifyChangedAsync(fight.GuildId);
    }

    /// <summary>The boss of a completed group with a summon left whose summon object this is, on this stage.</summary>
    private async Task<CoopBossDef?> SummonableAsync(long guildId, int stageId, int objectId)
    {
        var groupIds = await Clears.AsNoTracking()
            .Where(clear => clear.GuildId == guildId && clear.SummonCount > 0)
            .OrderBy(clear => clear.GroupId)
            .Select(clear => clear.GroupId)
            .ToListAsync();

        return groupIds
            .Select(registry.Boss)
            .FirstOrDefault(boss => boss is not null && boss.StageId == stageId && boss.ObjectId == objectId);
    }

    /// <summary>The guild member ranked first by damage on the boss (each character ranks alone).</summary>
    private async Task<BossContributor?> MvpAsync(MonsterEntity monster, HashSet<long> memberIds)
    {
        Dictionary<long, long> damageBy;
        lock (monster)
        {
            damageBy = monster.DamageBy
                .Where(entry => memberIds.Contains(entry.Key))
                .ToDictionary(entry => entry.Key, entry => entry.Value);
        }

        var characters = await guilds.CharactersAsync(damageBy.Keys);
        var contributors = damageBy.Select(entry => characters.TryGetValue(entry.Key, out var character)
            ? new BossContributor(character.Id, character.Name, character.ClassId, character.Level, entry.Value)
            : new BossContributor(entry.Key, "", 0, 0, entry.Value));

        return BossContributionRanking.Rank(contributors, _ => 0).FirstOrDefault()?.Leader;
    }

    private async Task MailRewardsAsync(long characterId, int presetId, IReadOnlyList<CoopMissionReward> rewards)
    {
        var items = rewards
            .Where(reward => reward.Type == RewardService.TypeItem)
            .Select(reward => (reward.Id, (int)reward.Count));
        var costs = rewards
            .Where(reward => reward.Type == RewardService.TypeMoney)
            .Select(reward => (reward.Id, reward.Count));

        await mail.SendPresetAsync(characterId, presetId, items, costs);
    }
}
