using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Mistgate.Game.Achievements;
using Mistgate.Game.Bosses;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.DeadValley;
using Mistgate.Game.GuildWars;
using Mistgate.Game.Guilds.Coop;
using Mistgate.Game.PlayerKill;
using Mistgate.Game.Quests;
using Mistgate.Game.World;
using Mistgate.Net.Handling;

namespace Mistgate.Game.Combat.Kills;

/// <summary>
/// Rewards of a monster kill (by a hit, CombatService, or a buff DoT, Game.Buffs.BuffKillRegistry), in this order:
///  - the guild war kill hook (battlefield objectives / scores, guild altars and sanctums);
///  - EXP for the killer and the party members near the kill (<see cref="KillParticipantService"/>, <see cref="KillExpService"/>);
///  - loot into the killer's bag, party members told what it got (<see cref="KillLootService"/>); a world / event boss
///    gives its loot by contribution rank instead (<see cref="BossRewardService"/>);
///  - kill-quest progress (QuestService.OnMonsterKilledAsync) and the monster kill play-data counters for the killer;
///  - Dead Valley points for the killer and the valley monster's stat bead drops (<see cref="DeadValleyBattleRegistry"/>);
///  - guild cooperative mission kills (<see cref="GuildCoopProgressService"/>) for the killer and the sharers;
///  - the killer's alignment points (<see cref="PkStateService.OnMonsterKilledAsync"/>).
/// Logs under the CombatService category, like before the split.
/// </summary>
public sealed class KillRewardService(
    KillParticipantService participants,
    KillExpService exp,
    KillLootService loot,
    BossRewardService bossRewards,
    QuestService quests,
    DeadValleyBattleRegistry deadValley,
    GuildCoopProgressService coopMissions,
    ILogger<KillRewardService> log)
{
    /// <summary>Kill rewards (EXP share, loot, quest progress) for a monster killed by <paramref name="killer"/> (hit or buff DoT).</summary>
    public async Task RewardKillAsync(PacketContext ctx, PlayerEntity killer, Zone zone, MonsterEntity monster)
    {
        log.LogInformation(
            "combat: {Name} killed monster {Monster} ({Uid})",
            killer.Name,
            monster.MonsterId,
            monster.Uid);

        await RunGuildWarHookAsync(ctx, killer, zone, monster);

        var sharers = participants.Sharers(killer, zone, monster);
        await exp.ShareAsync(ctx, killer, monster, sharers);

        if (bossRewards.Handles(monster))
        {
            await bossRewards.RewardAsync(killer, zone, monster);
        }
        else
        {
            await loot.DropAsync(killer, monster, sharers);
        }

        await quests.OnMonsterKilledAsync(ctx, killer.CharacterId, monster.MonsterId);
        await ctx.Services.GetRequiredService<PlayDataService>().RecordAsync(
            ctx,
            killer.CharacterId,
            PlayDataEvents.MonsterKilled(monster.MonsterId, monster.Template.Grade, zone.StageId));

        await deadValley.OnMonsterKilledAsync(killer, zone, monster);
        await coopMissions.OnMonsterKilledAsync(killer, zone, monster, sharers);

        await ctx.Services.GetRequiredService<PkStateService>().OnMonsterKilledAsync(zone, killer, monster);
    }

    /// <summary>Guild war objectives, scores, altars and sanctums; a failure there must not cost the other rewards.</summary>
    private async Task RunGuildWarHookAsync(PacketContext ctx, PlayerEntity killer, Zone zone, MonsterEntity monster)
    {
        try
        {
            var guildWars = ctx.Services.GetRequiredService<GuildWarService>();
            await guildWars.OnMonsterKilledAsync(zone, monster, killer);
        }
        catch (Exception exception)
        {
            log.LogWarning(exception, "combat: guild war kill hook failed for {Monster}", monster.MonsterId);
        }
    }
}
