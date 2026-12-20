using Microsoft.Extensions.Logging;
using Mistgate.Game.Buffs;
using Mistgate.Game.GuildWars.Battlefields;
using Mistgate.Game.Guilds;
using Mistgate.Game.Warp;
using Mistgate.Game.World;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Game.GuildWars.Tournament;

/// <summary>
/// Guild tournament skills (GUILD_TOURNAMENT_SKILL, the guild's saved setup) used on the battlefield by a commander (master / vice):
/// tactic points Skill_NeedCost, Skill_CoolTime; type 1/4 buff the own fighters (Skill_BuffId), 2 debuff the enemy, 3 open a summon
/// to the user (Warp_LimitTime s, joined with SKILL_SUMMON_JOIN within Skill_WarpRadius), 5 remove Delete_MonsterId monsters.
/// </summary>
public sealed class GuildTournamentSkillService(
    GuildWarBattlefieldService battlefields,
    GuildTournamentEntryService entries,
    GuildService guilds,
    BuffRegistry buffs,
    ILogger<GuildTournamentSkillService> log)
{
    private const int SkillTypeBuffOwn = 1;
    private const int SkillTypeDebuffEnemy = 2;
    private const int SkillTypeSummon = 3;
    private const int SkillTypeBuffOwnAlt = 4;
    private const int SkillTypeRemoveMonsters = 5;

    private CsvRow? Skill(int skillTid) => entries.Data.Table("GUILD_TOURNAMENT_SKILL").Find("SkillId", skillTid);

    public async Task<(PacketError Error, _guild_tournament_skill_use_info Info)> UseAsync(long characterId, int skillTid)
    {
        var info = new _guild_tournament_skill_use_info { GuildTournamentSkillTid = skillTid };

        if (Skill(skillTid) is not { } skill)
        {
            return (PacketError.GuildTournamentErrorSkillUseNotValidSkill, info);
        }

        if (battlefields.Registry.BattleOf(characterId) is not { Kind: GuildWarKind.Tournament } battle
            || battlefields.World.Find(characterId) is not { } user
            || user.ZoneUid != battle.Zone.Uid)
        {
            return (PacketError.GuildTournamentErrorNotGuildTournamentBattleField, info);
        }

        if (!battle.Fighting)
        {
            return (PacketError.GuildTournamentFailByInvalidReqInStatus, info);
        }

        if (await guilds.MineAsync(characterId) is not (var guild, var member) || !battle.Guilds.ContainsKey(guild.Id))
        {
            return (PacketError.GuildTournamentFailByInvalidReqOnlyMatchGuild, info);
        }

        if (member.Grade > GuildService.GradeVice)
        {
            return (PacketError.GuildNotAuthority, info);
        }

        var error = await CheckSkillAsync(battle, guild.Id, skill, skillTid);
        if (error != PacketError.None)
        {
            return (error, info);
        }

        var now = UnixTime.Now;
        var cost = skill.Int("Skill_NeedCost");
        battle.TacticPoints.AddOrUpdate(guild.Id, 0, (_, points) => points - cost);
        battle.SkillUsedAt[(guild.Id, skillTid)] = now;

        info.UseTime = (ulong)now;
        info.SkillPoint = battle.TacticPoints.GetValueOrDefault(guild.Id);

        await ApplyAsync(battle, skill, guild.Id, user);
        await NotifyAsync(battle, guild.Id, info);

        log.LogInformation(
            "tournament: battle {Id} guild {Guild} used skill {Skill} ({Left} points left)",
            battle.Id,
            guild.Id,
            skillTid,
            info.SkillPoint);

        return (PacketError.None, info);
    }

    /// <summary>The skill must be in the guild's setup (when it has one), off cooldown and affordable.</summary>
    private async Task<PacketError> CheckSkillAsync(GuildWarBattle battle, long guildId, CsvRow skill, int skillTid)
    {
        var entry = await entries.EntryAsync(guildId);
        var setup = GuildTournamentSkills.Parse(entry?.Skills ?? "");
        if (setup.Count > 0 && setup.All(saved => saved.GuildTournamentSkillTid != skillTid))
        {
            return PacketError.GuildTournamentErrorSkillUseNotValidSkill;
        }

        var now = UnixTime.Now;
        var onCooldown = battle.SkillUsedAt.TryGetValue((guildId, skillTid), out var lastUsed)
            && lastUsed + skill.Int("Skill_CoolTime") > now;
        if (onCooldown)
        {
            return PacketError.GuildTournamentErrorSkillUseCooltime;
        }

        if (battle.TacticPoints.GetValueOrDefault(guildId) < skill.Int("Skill_NeedCost"))
        {
            return PacketError.GuildTournamentErrorSkillUseNeedCost;
        }

        return PacketError.None;
    }

    private async Task ApplyAsync(GuildWarBattle battle, CsvRow skill, long guildId, PlayerEntity user)
    {
        var enemy = battle.Guilds.Keys.FirstOrDefault(id => id != guildId);
        var buffId = skill.Int("Skill_BuffId");

        switch (skill.Int("Skill_Type"))
        {
            case SkillTypeBuffOwn or SkillTypeBuffOwnAlt when buffId > 0:
                await BuffAsync(battle, guildId, buffId);
                break;

            case SkillTypeDebuffEnemy when buffId > 0:
                await BuffAsync(battle, enemy, buffId);
                break;

            case SkillTypeSummon:
                var summonUntil = UnixTime.Now + Math.Max(1, skill.Int("Warp_LimitTime"));
                battle.Summons[guildId] = (user.Position.Clone(), summonUntil, skill.Float("Skill_WarpRadius"));
                break;

            case SkillTypeRemoveMonsters:
                await RemoveMonstersAsync(battle, skill);
                break;
        }
    }

    private async Task RemoveMonstersAsync(GuildWarBattle battle, CsvRow skill)
    {
        var monsterIds = GuildWarSpots
            .Ints(skill["Delete_MonsterId_01"] + "," + skill["Delete_MonsterId_02"])
            .ToHashSet();

        var targets = battle.Zone.Monsters.Values
            .Where(monster => monsterIds.Contains(monster.MonsterId))
            .ToList();

        foreach (var monster in targets)
        {
            await battlefields.DespawnAsync(battle, monster.Uid);
        }
    }

    private async Task BuffAsync(GuildWarBattle battle, long guildId, int buffId)
    {
        foreach (var player in GuildTournamentFieldService.GuildPlayers(battle, guildId))
        {
            await buffs.AttachAsync(BuffRegistry.Player(player.CharacterId), buffId, 1, zoneUid: battle.Zone.Uid, roll: false);
        }
    }

    /// <summary>Own guild: GAME_CLIENT_NTF_GUILD_TOURNAMENT_SKILL_USE; enemy: _SKILL_USE_TO_OTHER_GUILD.</summary>
    private static async Task NotifyAsync(GuildWarBattle battle, long guildId, _guild_tournament_skill_use_info info)
    {
        var ownNotice = new GAME_CLIENT_NTF_GUILD_TOURNAMENT_SKILL_USE { SkillUseInfo = info };
        await GuildTournamentFieldService.SendGuildAsync(battle, guildId, PacketType.GameClientNtfGuildTournamentSkillUse, ownNotice);

        var enemy = battle.Guilds.Keys.FirstOrDefault(id => id != guildId);
        if (enemy == 0)
        {
            return;
        }

        var enemyNotice = new GAME_CLIENT_NTF_GUILD_TOURNAMENT_SKILL_USE_TO_OTHER_GUILD
        {
            EnemySkillUseInfo = new _guild_tournament_enemy_skill_use_info
            {
                GuildTournamentSkillTid = info.GuildTournamentSkillTid,
                UseTime = info.UseTime,
            },
        };
        await GuildTournamentFieldService.SendGuildAsync(
            battle,
            enemy,
            PacketType.GameClientNtfGuildTournamentSkillUseToOtherGuild,
            enemyNotice);
    }

    /// <summary>CLIENT_GAME_REQ_GUILD_TOURNAMENT_SKILL_SUMMON_JOIN: join the guild's open summon = warp next to the summoner.</summary>
    public async Task<PacketError> SummonJoinAsync(PacketContext ctx)
    {
        if (ctx.Session.CharacterId is not { } characterId
            || battlefields.Registry.BattleOf(characterId) is not { Kind: GuildWarKind.Tournament } battle)
        {
            return PacketError.GuildTournamentErrorNotGuildTournamentBattleField;
        }

        if (!battle.Fighting)
        {
            return PacketError.GuildTournamentFailByInvalidReqInStatus;
        }

        var guildId = battle.Users.TryGetValue(characterId, out var user) ? user.GuildId : 0;
        if (!battle.Summons.TryGetValue(guildId, out var summon) || summon.Until < UnixTime.Now)
        {
            return PacketError.GuildTournamentErrorSkillUseSummonNotJoinCondition;
        }

        // Land at a random spot within half the summon radius around the summoner.
        var angle = Random.Shared.NextDouble() * Math.PI * 2;
        var distance = Random.Shared.NextDouble() * Math.Max(0, summon.Radius) * 0.5;
        var target = new WarpTarget(
            battle.StageId,
            summon.At.X + (float)(Math.Cos(angle) * distance),
            summon.At.Y + (float)(Math.Sin(angle) * distance),
            summon.At.Z)
        {
            ZoneUid = battle.Zone.Uid,
        };

        var result = await battlefields.Warps.WarpAsync(ctx, target);

        return result == 0 ? PacketError.None : (PacketError)result;
    }
}
