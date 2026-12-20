using Microsoft.Extensions.Logging;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.GuildWars.Altars;
using Mistgate.Game.GuildWars.Battlefields;
using Mistgate.Game.Guilds;
using Mistgate.Game.World;

namespace Mistgate.Game.GuildWars;

/// <summary>
/// The battle lifecycle shared by every guild war, driven by <see cref="GuildWarRegistry"/>'s clock:
/// <list type="bullet">
/// <item>phase changes (<see cref="OnPhaseAsync"/>): the war's own non-battle phases (application, bracket, auction), then
/// Ready / Battle open the round's battlefields (<see cref="IGuildWar.OpenAsync"/>) and start the fight (objectives), Ended settles
/// (<see cref="IGuildWar.SettleAsync"/>: results, dominion owners, reward mails), Idle closes; the new status is pushed to everyone;</item>
/// <item>per-second ticks: the war's own step, objective respawns, end of time, everyone out after the result time;</item>
/// <item>kills (CombatService hook): fighter scores, the war's objective rules; guild altars / sanctums outside battles.</item>
/// </list>
/// The rules of each war live in its own service (<see cref="GuildWarKindService"/>); entering / leaving in
/// <see cref="GuildWarEntryService"/>.
/// </summary>
public sealed class GuildWarService(
    GuildWarRegistry registry,
    GuildWarKindService kinds,
    GuildWarBattlefieldService battlefields,
    GuildWarEntryService entry,
    GuildAltarService altars,
    GuildService guilds,
    ILogger<GuildWarService> log)
{
    /// <summary>Largest unix time a DateTimeOffset can show (open-ended segments are clamped to it for logging).</summary>
    private const long MaxLoggableUnixTime = 253402300799;

    /// <summary>A war site entered a new phase (called by the registry clock).</summary>
    public async Task OnPhaseAsync(GuildWarSegment segment)
    {
        log.LogInformation(
            "guild war: {Kind} {Site} -> {Phase} round {Round} ({Start:u} - {End:u}){Forced}",
            segment.Kind,
            segment.SiteId,
            segment.Phase,
            segment.Round,
            DateTimeOffset.FromUnixTimeSeconds(segment.Start),
            DateTimeOffset.FromUnixTimeSeconds(Math.Min(segment.End, MaxLoggableUnixTime)),
            segment.Forced ? " [forced]" : "");

        var war = kinds.For(segment.Kind);
        await war.OnPhaseAsync(segment);
        await RunBattlePhaseAsync(war, segment);
        await war.BroadcastStatusAsync(segment);
    }

    /// <summary>Fighting starts: objectives appear, everyone inside gets the battlefield state.</summary>
    public async Task StartBattleAsync(GuildWarBattle battle)
    {
        lock (battle.Sync)
        {
            if (battle.Phase == GuildWarPhase.Battle)
            {
                return;
            }

            battle.Phase = GuildWarPhase.Battle;
        }

        await kinds.For(battle.Kind).OnBattleStartAsync(battle);

        foreach (var player in battle.Zone.Players.Values.ToList())
        {
            await entry.SendZoneEnterInfoAsync(battle, player);
        }

        log.LogInformation(
            "guild war: battle {Id} {Kind} {Site} r{Round} FIGHT ({Objectives} objectives, ends {End:u})",
            battle.Id,
            battle.Kind,
            battle.SiteId,
            battle.Round,
            battle.Objectives.Count,
            DateTimeOffset.FromUnixTimeSeconds(battle.EndsAt));
    }

    /// <summary>Time is up (or the war was decided, <paramref name="winnerGuildId"/>): settle once; players leave after the result time.</summary>
    public async Task EndBattleAsync(GuildWarBattle battle, long winnerGuildId = -1)
    {
        lock (battle.Sync)
        {
            if (battle.Settled)
            {
                return;
            }

            battle.Settled = true;
            battle.Phase = GuildWarPhase.Ended;
            battle.EndsAt = Math.Min(battle.EndsAt, UnixTime.Now);

            if (winnerGuildId >= 0)
            {
                battle.WinnerGuildId = winnerGuildId;
            }
        }

        try
        {
            await kinds.For(battle.Kind).SettleAsync(battle);
        }
        catch (Exception exception)
        {
            log.LogWarning(exception, "guild war: settling battle {Id} failed", battle.Id);
        }

        await battlefields.DespawnObjectivesAsync(battle);

        log.LogInformation(
            "guild war: battle {Id} {Kind} {Site} r{Round} ENDED winner {Winner}",
            battle.Id,
            battle.Kind,
            battle.SiteId,
            battle.Round,
            battle.WinnerGuildId);
    }

    /// <summary>Send everyone out of an instance battlefield and drop it.</summary>
    public async Task CloseBattleAsync(GuildWarBattle battle)
    {
        if (!battle.Settled)
        {
            await EndBattleAsync(battle);
        }

        if (battle.Instanced)
        {
            foreach (var player in battle.Zone.Players.Values.ToList())
            {
                await entry.KickAsync(player.CharacterId);
            }
        }

        registry.Remove(battle);
    }

    /// <summary>Per-second battle step (registry clock).</summary>
    public async Task TickAsync(GuildWarBattle battle, long now)
    {
        if (battle.Phase == GuildWarPhase.Ended)
        {
            // Results are shown for a while, then everyone is sent out.
            if (now >= battle.EndsAt + GuildWarSchedule.ShortEndSeconds)
            {
                await CloseBattleAsync(battle);
            }

            return;
        }

        if (battle.Phase == GuildWarPhase.Ready && battle.BattleAt > 0 && now >= battle.BattleAt)
        {
            await StartBattleAsync(battle);
        }

        if (battle.Phase != GuildWarPhase.Battle)
        {
            return;
        }

        if (battle.EndsAt > 0 && now >= battle.EndsAt)
        {
            await EndBattleAsync(battle);
            return;
        }

        var dueObjectives = battle.Objectives
            .Where(objective => objective.RespawnAt > 0 && now >= objective.RespawnAt)
            .ToList();

        foreach (var objective in dueObjectives)
        {
            objective.RespawnAt = 0;
            await battlefields.RespawnObjectiveAsync(battle, objective, objective.OwnerGuildId);
        }

        await kinds.For(battle.Kind).TickAsync(battle, now);
    }

    /// <summary>Kill hook (CombatService): battle scores and war objectives; guild altars / sanctums outside battles.</summary>
    public async Task OnMonsterKilledAsync(Zone zone, MonsterEntity monster, PlayerEntity killer)
    {
        var battle = registry.BattleIn(zone.Uid);
        var objective = battle?.ObjectiveOf(monster.Uid);

        if (objective is null)
        {
            await altars.OnKillAsync(zone, monster, killer);
        }

        if (battle is null || !battle.Fighting)
        {
            return;
        }

        var guildId = await GuildIdOfAsync(killer.CharacterId);
        var fighter = battle.User(killer.CharacterId, killer.Name, guildId, killer.ClassId);

        if (objective is null)
        {
            fighter.Add(0, 0, 1, UnixTime.Now);
            return;
        }

        objective.Destroyed = true;
        await kinds.For(battle.Kind).OnObjectiveKilledAsync(battle, objective, monster, killer, guildId);
    }

    /// <summary>PvP kill on a battlefield (for the PvP combat path): the war's player-kill scoring.</summary>
    public async Task OnPlayerKilledAsync(PlayerEntity victim, PlayerEntity killer)
    {
        if (registry.BattleIn(victim.ZoneUid) is not { Fighting: true } battle || battle.Zone.Uid != killer.ZoneUid)
        {
            return;
        }

        var killerGuildId = await GuildIdOfAsync(killer.CharacterId);
        var victimGuildId = await GuildIdOfAsync(victim.CharacterId);

        if (killerGuildId == 0 || killerGuildId == victimGuildId)
        {
            return;
        }

        await kinds.For(battle.Kind).OnPlayerKillAsync(battle, killer, killerGuildId, victimGuildId);
    }

    private async Task RunBattlePhaseAsync(IGuildWar war, GuildWarSegment segment)
    {
        // Battles of another round / cycle / operator run are over for good
        // (e.g. an operator run cleared back to the schedule).
        var staleBattles = registry.BattlesOf(segment.Kind, segment.SiteId)
            .Where(battle =>
                battle.Round != segment.Round || battle.Cycle != segment.Cycle || battle.Forced != segment.Forced)
            .ToList();

        foreach (var stale in staleBattles)
        {
            await CloseBattleAsync(stale);
        }

        switch (segment.Phase)
        {
            case GuildWarPhase.Ready or GuildWarPhase.Battle:
                await OpenRoundAsync(war, segment);
                break;

            case GuildWarPhase.Ended:
                foreach (var battle in RoundBattles(segment))
                {
                    await EndBattleAsync(battle);
                }

                break;

            case GuildWarPhase.Idle:
                foreach (var battle in registry.BattlesOf(segment.Kind, segment.SiteId).ToList())
                {
                    await CloseBattleAsync(battle);
                }

                break;
        }
    }

    /// <summary>Ready / Battle: open the round's battlefields when missing, set their times and start the fight.</summary>
    private async Task OpenRoundAsync(IGuildWar war, GuildWarSegment segment)
    {
        // An operator-sealed site or a cancelled cycle has no battlefield.
        if (segment.Sealed || segment.Cancelled)
        {
            return;
        }

        var battles = RoundBattles(segment);
        if (battles.Count == 0)
        {
            battles = await war.OpenAsync(segment);
        }

        foreach (var battle in battles)
        {
            battle.BattleAt = segment.BattleStart;
            battle.EndsAt = segment.BattleEnd;

            if (segment.Phase == GuildWarPhase.Battle && battle.Phase != GuildWarPhase.Battle)
            {
                await StartBattleAsync(battle);
            }
        }
    }

    /// <summary>The live battles of a segment's round.</summary>
    private List<GuildWarBattle> RoundBattles(GuildWarSegment segment)
    {
        return registry.BattlesOf(segment.Kind, segment.SiteId)
            .Where(battle =>
                battle.Round == segment.Round && battle.Cycle == segment.Cycle && battle.Forced == segment.Forced)
            .ToList();
    }

    private async Task<long> GuildIdOfAsync(long characterId)
    {
        var member = await guilds.MemberAsync(characterId);

        return member?.GuildId ?? 0;
    }
}
