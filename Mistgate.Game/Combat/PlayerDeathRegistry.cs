using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Mistgate.Game.Achievements;
using Mistgate.Game.Arena;
using Mistgate.Game.Buffs;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.CompetitiveRaids;
using Mistgate.Game.DeadValley;
using Mistgate.Game.Duel;
using Mistgate.Game.Party;
using Mistgate.Game.PlayerKill;
using Mistgate.Game.World;
using Mistgate.Game.WorldServers;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.Combat;

/// <summary>
/// Damage to a player from a buff or a reflect (a blow of its duel opponent leaves it at 1 HP and decides the duel), and
/// a player died in a zone: KeepType_Die 0 buffs go, the monsters after it drop their pending strike, GAME_CLIENT_DIE with
/// the stage's REVIVAL costs and the stage's death penalties (experience, injury, steal), a Dead Valley fighter's death (and its killer's points) counts, an
/// Arena fighter goes down for the round and a Competitive Raid raider's enemy killer scores, a death to a player goes to
/// the player kill consequences (<see cref="PvpKillService"/>; a death to the duel opponent costs no death penalty) and pays the bounties on the victim
/// (<see cref="WantedBountyService"/>; not for a kill inside a team fight), a duelist killed by anyone but its opponent
/// ends its duel without a winner, and an expedition visitor loses a life. Deaths and player kills (duels and team fights
/// aside) count on the play-data counters. The players around see the death (BROADCAST_DIE_USER), and so does the
/// victim's party.
/// </summary>
public sealed class PlayerDeathRegistry(
    GameTables data,
    BuffDetachRegistry buffs,
    DuelWatchRegistry duels,
    PlayDataRecorderRegistry playData,
    IServiceScopeFactory scopes,
    WorldService world,
    PartyMemberNotifyRegistry party,
    ILogger<PlayerDeathRegistry> log)
{
    /// <summary>
    /// Takes <paramref name="damage"/> from the player as one blow of the attacker (entity type / uid); neither a blow of
    /// its duel opponent nor one a last-stand state saves it from (<paramref name="keepsOneHp"/>) takes the last HP. The
    /// loss is <see cref="PlayerHpLoss.Spared"/> only when the duel rule kept the loser alive (the blow decides the duel).
    /// </summary>
    public PlayerHpLoss TakeDamage(PlayerEntity victim, long damage, int attackerType, ulong attackerUid, bool keepsOneHp = false)
    {
        var duelBlow = duels.IsOpponent(victim.CharacterId, attackerType, attackerUid);
        var loss = victim.TakeDamage(damage, duelBlow || keepsOneHp ? 1 : 0);

        return loss with { Spared = loss.Spared && duelBlow && !keepsOneHp };
    }

    /// <summary>What a blow of <see cref="TakeDamage"/> leaves: the death with its killer, or the duel its opponent decided.</summary>
    public async Task AfterDamageAsync(Zone zone, PlayerEntity victim, PlayerHpLoss loss, int attackerType, ulong attackerUid)
    {
        if (loss.Killed)
        {
            await buffs.OnDiedAsync(BuffRegistry.Player(victim.CharacterId));
            await PlayerDiedAsync(zone, victim, attackerType, attackerUid);
        }
        else if (loss.Spared && zone.Players.GetValueOrDefault((long)attackerUid) is { } winner)
        {
            await duels.OnDecidedAsync(winner, victim);
        }
    }

    /// <summary>A player died to something other than a monster strike (player hit, buff DoT): attacker by entity type / uid.</summary>
    public async Task PlayerDiedAsync(Zone zone, PlayerEntity victim, int attackerType, ulong attackerUid)
    {
        if (attackerType == EntityTypes.Monster && zone.Monsters.GetValueOrDefault(attackerUid) is { } killer)
        {
            await PlayerDiedAsync(zone, victim, killer);
            return;
        }

        var die = DiePacket(zone, attackerType, attackerUid);
        var playerKiller = attackerType == EntityTypes.User ? zone.Players.GetValueOrDefault((long)attackerUid) : null;
        die.AttackerName = playerKiller?.Name ?? "";

        if (!duels.IsOpponent(victim.CharacterId, attackerType, attackerUid))
        {
            await PenalizeAsync(zone, victim, playerKiller, die);
        }

        await victim.SendToAsync(PacketType.GameClientDie, die);
        await BroadcastDeathAsync(victim, attackerType, attackerUid);
        await playData.RecordAsync(victim.CharacterId, PlayDataEvents.Died());
        await OnContestDeathAsync(zone, victim, attackerType, attackerUid);
        await duels.OnPlayerDiedAsync(victim, playerKiller?.CharacterId ?? 0);

        if (playerKiller is not null)
        {
            await OnPlayerKilledAsync(zone, victim, playerKiller);
        }

        await OnVisitorDiedAsync(victim);
    }

    /// <summary>A monster killed the player.</summary>
    public async Task PlayerDiedAsync(Zone zone, PlayerEntity victim, MonsterEntity killer)
    {
        // KeepType_Die 0 buffs go
        await buffs.OnDiedAsync(BuffRegistry.Player(victim.CharacterId));

        var attackers = zone.Monsters.Values
            .Where(monster => monster.TargetCharacterId == victim.CharacterId || monster.StrikeTarget == victim.CharacterId)
            .ToList();

        foreach (var attacker in attackers)
        {
            // the FSM sees the dead target as TargetEmpty next tick
            lock (attacker)
            {
                attacker.StrikeAt = null;
            }
        }

        var die = DiePacket(zone, EntityTypes.Monster, killer.Uid);
        die.AttackerTid = killer.MonsterId;
        await PenalizeAsync(zone, victim, null, die);
        await victim.SendToAsync(PacketType.GameClientDie, die);
        await BroadcastDeathAsync(victim, EntityTypes.Monster, killer.Uid);
        await playData.RecordAsync(victim.CharacterId, PlayDataEvents.Died());

        log.LogInformation(
            "combat: {Name} was killed by monster {Monster} ({Uid})",
            victim.Name,
            killer.MonsterId,
            killer.Uid);

        await OnContestDeathAsync(zone, victim, EntityTypes.Monster, killer.Uid);
        await duels.OnPlayerDiedAsync(victim, 0);
        await OnVisitorDiedAsync(victim);
    }

    /// <summary>
    /// The death to the players who see the victim (the victim itself has GAME_CLIENT_DIE); the counterpart of the revival
    /// broadcast.
    /// </summary>
    private async Task BroadcastDeathAsync(PlayerEntity victim, int attackerType, ulong attackerUid)
    {
        var died = new _packet_s_dieuser
        {
            Uid = (ulong)victim.CharacterId,
            AttackerType = attackerType,
            AttackerUid = attackerUid,
        };

        await world.BroadcastAsync(victim, PacketType.GameClientBroadcastDieUser, died);
        await party.AliveAsync(victim, alive: false);
    }

    /// <summary>GAME_CLIENT_DIE with the stage's REVIVAL immediate cost and safety delay.</summary>
    private _packet_game_client_die DiePacket(Zone zone, int attackerType, ulong attackerUid)
    {
        var revival = data.Table("REVIVAL").Find("StageId", zone.StageId);

        return new _packet_game_client_die
        {
            RevivalCostType = (uint)Math.Max(0, revival?.Int("ImmediateCostType") ?? 0),
            RevivalCostValue = (ulong)Math.Max(0, revival?.Long("ImmediateCostValue") ?? 0),
            RevivalDelayMs = (ulong)Math.Max(0, (revival?.Int("SafetyDelayTime") ?? 0) * 1000L),
            AttackerType = attackerType,
            AttackerUid = attackerUid,
        };
    }

    /// <summary>The death penalties of the stage (<see cref="DeathPenaltyService"/>), shown on <paramref name="die"/>.</summary>
    private async Task PenalizeAsync(Zone zone, PlayerEntity victim, PlayerEntity? killer, _packet_game_client_die die)
    {
        try
        {
            using var scope = scopes.CreateScope();

            await scope.ServiceProvider.GetRequiredService<DeathPenaltyService>().ApplyAsync(zone, victim, killer, die);
        }
        catch (Exception exception)
        {
            log.LogWarning(exception, "combat: death penalties of {Name} failed", victim.Name);
        }
    }

    private async Task OnPlayerKilledAsync(Zone zone, PlayerEntity victim, PlayerEntity killer)
    {
        log.LogInformation("combat: {Name} was killed by player {Killer}", victim.Name, killer.Name);

        using var scope = scopes.CreateScope();
        var kills = scope.ServiceProvider.GetRequiredService<PvpKillService>();
        var duelKill = kills.InDuel(killer, victim);
        var victimChaotic = kills.IsChaotic(victim.PkGrade);
        var victimWanted = victim.WantedUntil > DateTime.UtcNow;

        var playerKill = await kills.OnKilledAsync(zone, victim, killer.CharacterId);

        // duels and team fights (Dead Valley, guild war battlefields, Arena, Competitive Raid) are no player kills:
        // no kill counts and no bounty paid, so a bounty cannot be handed to a friend on the other team
        if (!duelKill && playerKill)
        {
            await playData.RecordAsync(killer.CharacterId, PlayDataEvents.PlayerKilled(victimChaotic, victimWanted));
            await playData.RecordAsync(victim.CharacterId, PlayDataEvents.KilledByPlayer());
            await scope.ServiceProvider.GetRequiredService<WantedBountyService>().OnKilledAsync(victim, killer);
        }
    }

    /// <summary>
    /// A death inside a team contest: a Dead Valley fighter's (<see cref="DeadValleyBattleRegistry"/>, resolved on use: the
    /// valley's stat beads work through the buff system, which reports buff kills here), an Arena fighter's
    /// (<see cref="ArenaMatchRegistry"/>) or a Competitive Raid raider's (<see cref="CompeteRaidRegistry"/>).
    /// </summary>
    private async Task OnContestDeathAsync(Zone zone, PlayerEntity victim, int attackerType, ulong attackerUid)
    {
        using var scope = scopes.CreateScope();
        var services = scope.ServiceProvider;

        await services.GetRequiredService<DeadValleyBattleRegistry>().OnPlayerDiedAsync(zone, victim, attackerType, attackerUid);
        await services.GetRequiredService<ArenaMatchRegistry>().OnPlayerDiedAsync(zone, victim, attackerType, attackerUid);
        await services.GetRequiredService<CompeteRaidRegistry>().OnPlayerDiedAsync(zone, victim, attackerType, attackerUid);
    }

    /// <summary>Expedition lives (Game.WorldServers.WorldRegistry): every death of a visitor costs one.</summary>
    private async Task OnVisitorDiedAsync(PlayerEntity victim)
    {
        using var scope = scopes.CreateScope();

        await scope.ServiceProvider.GetRequiredService<WorldRegistry>().OnPlayerDiedAsync(victim);
    }
}
