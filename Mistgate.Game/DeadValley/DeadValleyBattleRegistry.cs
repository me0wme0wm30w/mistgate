using System.Collections.Concurrent;
using Google.Protobuf;
using Mistgate.Game.Combat;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Runtime;
using Mistgate.Game.World;
using Mistgate.Protocol;
using static Mistgate.Game.DeadValley.DeadValleyBattleBroadcast;

namespace Mistgate.Game.DeadValley;

/// <summary>
/// Live Dead Valley battles, one per valley zone. Points come from <see cref="DeadValleyRulesRegistry"/> as they are
/// earned (monster kills, player kills, stat beads, revivals); each change is pushed at once: the fighter's team gets
/// GAME_CLIENT_DEADVALLEY_UPDATE_SCORE and every fighter GAME_CLIENT_DEADVALLEY_NOTIFY_TEAM_RANK. A battle is dropped
/// when no fighter's battle time is running any more.
/// Stat beads (<see cref="DeadValleyBeadRegistry"/>): valley monsters drop them, an absorbed bead grows the fighter's
/// stat buff and every fighter is shown its new bead level (GAME_CLIENT_DEADVALLEY_BUFF_INFO); a dying fighter loses
/// part of its bead levels (told with GAME_CLIENT_DEADVALLEY_PLAYER_BUFF_INFO), which fall as beads at its death spot.
/// A fighter defeating an enemy is announced to the whole battle (<see cref="DeadValleyKillFeed"/>).
/// Each valley zone runs one battle window at a time: an entrant once its time is over starts a new battle, while the
/// fighters of the ended one are still finished from it (DeadValleyBattleEndRegistry ends those who are away).
/// Restart: snapshot; every battle with a fighter left comes back with its teams and points, and a fighter returning to
/// the valley carries on where it was.
/// </summary>
public sealed class DeadValleyBattleRegistry(DeadValleyRulesRegistry rules, DeadValleyBeadRegistry beads)
    : ISnapshotState<List<SavedDeadValleyBattle>>
{
    private readonly ConcurrentDictionary<long, DeadValleyBattle> _battles = new();
    private readonly ConcurrentDictionary<long, DeadValleyBattle> _battleOf = new();

    public string StateKey => "deadvalley.battles";

    public List<SavedDeadValleyBattle> Capture()
    {
        return _battles.Values
            .Concat(_battleOf.Values)
            .Distinct()
            .Select(battle =>
            {
                lock (battle)
                {
                    return SavedDeadValleyBattle.Of(battle);
                }
            })
            .ToList();
    }

    public Task RestoreAsync(List<SavedDeadValleyBattle> snapshot)
    {
        foreach (var saved in snapshot)
        {
            var battle = saved.ToBattle(rules.TeamCount);
            foreach (var fighter in battle.Fighters.Where(fighter => !fighter.Finished))
            {
                _battleOf[fighter.CharacterId] = battle;
            }

            // the zone's latest battle window is its current battle
            _battles.AddOrUpdate(saved.ZoneUid, battle, (_, current) => current.EndsAt >= battle.EndsAt ? current : battle);
        }

        return Task.CompletedTask;
    }

    /// <summary>The live battles.</summary>
    public IEnumerable<DeadValleyBattle> Battles => _battles.Values;

    /// <summary>
    /// Put the player into the battle of its valley zone: a returning fighter into its own running battle, anyone else into
    /// the zone's running battle (the first fighter of a battle sets its info and end time; a late entrant fights until it
    /// is over). Every fighter gets the teams (GAME_CLIENT_DEADVALLEY_BATTLE_START) and the players around see the fighter
    /// with its team. Returns when the joined battle is over (unix seconds); 0 when nothing was joined: the player's own
    /// battle is over (it must be finished first) or its own time (<paramref name="endsAt"/>) is.
    /// </summary>
    public async Task<long> JoinAsync(Zone zone, PlayerEntity player, int infoId = 0, long endsAt = 0)
    {
        if (_battleOf.TryGetValue(player.CharacterId, out var previous) && previous.ZoneUid != zone.Uid)
        {
            Forfeit(player.CharacterId);
        }

        if (Claim(zone.Uid, player.CharacterId, endsAt, UnixTime.Now) is not { } battle)
        {
            return 0;
        }

        DeadValleyFighter fighter;
        GAME_CLIENT_DEADVALLEY_BATTLE_START start;
        List<PlayerEntity> everyone;

        lock (battle)
        {
            if (battle.EndsAt == 0)
            {
                (battle.InfoId, battle.EndsAt) = (infoId, endsAt);
            }

            fighter = battle.Join(player);
            player.DeadValleyTeam = fighter.Team;
            player.DeadValleyBeadLevel = beads.Level(player.CharacterId);
            start = new GAME_CLIENT_DEADVALLEY_BATTLE_START();
            start.DeadValleyTeamInfoList.AddRange(battle.TeamInfos());
            everyone = ActivePlayers(battle);
        }

        await SendAsync(everyone, PacketType.GameClientDeadvalleyBattleStart, start);
        await PushAsync(battle, fighter);

        var (appearId, appear) = player.AppearPacket();
        await SendAsync(AoiVisibility.Watchers(zone, AoiKey.Of(player)), appearId, appear);

        return battle.EndsAt;
    }

    /// <summary>Fighters still in a battle whose time was over at <paramref name="endedBy"/> (unix seconds).</summary>
    public IReadOnlyList<long> Overdue(long endedBy) => _battleOf.Keys.Where(characterId => BattleOver(characterId, endedBy)).ToList();

    /// <summary>The character is still in a battle whose time was over at <paramref name="now"/> (unix seconds).</summary>
    public bool BattleOver(long characterId, long now) =>
        _battleOf.TryGetValue(characterId, out var battle) && battle.EndsAt > 0 && battle.EndsAt <= now;

    /// <summary>A packet to every fighter of the battle whose battle time runs.</summary>
    public async Task SendToBattleAsync(DeadValleyBattle battle, PacketType id, IMessage message)
    {
        List<PlayerEntity> everyone;
        lock (battle)
        {
            everyone = ActivePlayers(battle);
        }

        await SendAsync(everyone, id, message);
    }

    /// <summary>The character's fighter while its battle time runs (null outside a battle).</summary>
    public DeadValleyFighter? Fighter(long characterId)
    {
        return _battleOf.TryGetValue(characterId, out var battle) && battle.Find(characterId) is { Finished: false } fighter
            ? fighter
            : null;
    }

    public Task OnMonsterKilledAsync(PlayerEntity killer, int monsterId) =>
        ScoreAsync(killer.CharacterId, () => rules.MonsterKill(monsterId));

    /// <summary>A valley monster was killed: the killer scores and the monster's bead drops fall around it.</summary>
    public async Task OnMonsterKilledAsync(PlayerEntity killer, Zone zone, MonsterEntity monster)
    {
        await OnMonsterKilledAsync(killer, monster.MonsterId);

        if (rules.IsValley(zone.StageId))
        {
            await beads.DropFromMonsterAsync(zone, monster);
        }
    }

    /// <summary>A stat bead was absorbed: the fighter scores it, its stat buff grows and the battle sees its bead level.</summary>
    public async Task OnObjectUsedAsync(PlayerEntity player, long objectId)
    {
        await ScoreAsync(player.CharacterId, () => rules.Bead(objectId));

        if (beads.IsBead((int)objectId))
        {
            var maxed = await beads.AbsorbAsync(player, (int)objectId);
            await SendBeadLevelAsync(player, maxed);
        }
    }

    /// <summary>A fighter revived another player: it scores only for a teammate of its own battle still fighting.</summary>
    public async Task OnRevivedAsync(PlayerEntity reviver, PlayerEntity revived)
    {
        var (reviverId, revivedId) = (reviver.CharacterId, revived.CharacterId);
        if (InBattleOf(reviverId, battle => battle.AreTeammates(reviverId, revivedId)))
        {
            await ScoreAsync(reviver.CharacterId, rules.Revival);
        }
    }

    /// <summary>Both characters fight in the same battle, on different teams.</summary>
    public bool AreEnemies(long characterId, long otherId) =>
        InBattleOf(characterId, battle => battle.AreEnemies(characterId, otherId));

    /// <summary>
    /// A fighter died: one more death, part of its bead levels fall as beads at its death spot, and a kill by an enemy
    /// fighter scores for the victim's class and is announced to the battle.
    /// </summary>
    public async Task OnPlayerDiedAsync(Zone zone, PlayerEntity victim, int attackerType, ulong attackerUid)
    {
        if (Fighter(victim.CharacterId) is not { } dead || !_battleOf.TryGetValue(victim.CharacterId, out var battle))
        {
            return;
        }

        DeadValleyFighter? killer;
        lock (battle)
        {
            dead.Deaths++;

            killer = attackerType == EntityTypes.User ? battle.Find((long)attackerUid) : null;
            if (killer is { Finished: false } && killer.Team != dead.Team)
            {
                killer.Kills++;
                killer.Score += rules.PlayerKill(victim.ClassId);
            }
            else
            {
                killer = null;
            }
        }

        await LoseBeadsAsync(zone, victim);

        if (killer is not null)
        {
            await PushAsync(battle, killer);
            await AnnounceKillAsync(battle, killer, dead);
        }
    }

    /// <summary>
    /// The fighter's battle time is over: its final standing (team rank, MVP) and the battle's results. Null when the
    /// character was not fighting.
    /// </summary>
    public DeadValleyOutcome? Finish(long characterId)
    {
        if (Fighter(characterId) is not { } fighter || !_battleOf.TryRemove(characterId, out var battle))
        {
            return null;
        }

        DeadValleyOutcome outcome;
        lock (battle)
        {
            fighter.Finished = true;
            fighter.LeaveValleyLook();

            var mvp = battle.Mvp(rules.MvpTeamRankLimit);
            var teams = battle.Results(mvp?.CharacterId ?? 0);
            var winners = teams.Where(team => team.TeamRank == 1).ToList();

            outcome = new DeadValleyOutcome(
                characterId,
                fighter.Score,
                fighter.Kills,
                fighter.Deaths,
                battle.TeamRank(fighter.Team),
                mvp == fighter,
                mvp?.Name ?? "",
                winners.Count == 1 ? winners[0].PartyHeaderType : 0,
                teams);
        }

        DropIfOver(battle);

        return outcome;
    }

    /// <summary>The fighter left before its battle time was over: it leaves the battle and its points with it.</summary>
    public DeadValleyFighter? Forfeit(long characterId)
    {
        if (!_battleOf.TryRemove(characterId, out var battle))
        {
            return null;
        }

        DeadValleyFighter? fighter;
        lock (battle)
        {
            fighter = battle.Find(characterId);
            battle.Remove(characterId);
            if (fighter is not null)
            {
                fighter.LeaveValleyLook();
            }
        }

        DropIfOver(battle);

        return fighter;
    }

    private async Task ScoreAsync(long characterId, Func<int> points)
    {
        if (Fighter(characterId) is not { } fighter || !_battleOf.TryGetValue(characterId, out var battle))
        {
            return;
        }

        var earned = points();
        if (earned <= 0)
        {
            return;
        }

        lock (battle)
        {
            fighter.Score += earned;
        }

        await PushAsync(battle, fighter);
    }

    /// <summary>The victim's lost bead levels (to the victim) and its new bead level (to the battle).</summary>
    private async Task LoseBeadsAsync(Zone zone, PlayerEntity victim)
    {
        var lost = await beads.LoseAsync(zone, victim);
        if (lost.Count == 0)
        {
            return;
        }

        await SendLostBeadsAsync(victim, lost);
        await SendBeadLevelAsync(victim, false);
    }

    /// <summary>The player's bead level to every fighter of its battle (only to the player outside a battle).</summary>
    private async Task SendBeadLevelAsync(PlayerEntity player, bool maxed)
    {
        player.DeadValleyBeadLevel = beads.Level(player.CharacterId);
        var info = BeadLevel(player, maxed);

        if (_battleOf.TryGetValue(player.CharacterId, out var battle))
        {
            await SendToBattleAsync(battle, PacketType.GameClientDeadvalleyBuffInfo, info);
            return;
        }

        await player.SendToAsync(PacketType.GameClientDeadvalleyBuffInfo, info);
    }

    /// <summary>
    /// The battle the character joins, claimed for it: its own battle while that runs, else the zone's current battle.
    /// Null when its own battle is over or its own time (<paramref name="endsAt"/>) is.
    /// </summary>
    private DeadValleyBattle? Claim(long zoneUid, long characterId, long endsAt, long now)
    {
        if (_battleOf.TryGetValue(characterId, out var own))
        {
            return !BattleOver(characterId, now) && _battleOf.TryUpdate(characterId, own, own) ? own : null;
        }

        if (endsAt != 0 && endsAt <= now)
        {
            return null;
        }

        var battle = CurrentBattle(zoneUid, now);

        return _battleOf.TryAdd(characterId, battle) ? battle : null;
    }

    /// <summary>The zone's battle, or a new one once its battle time is over.</summary>
    private DeadValleyBattle CurrentBattle(long zoneUid, long now)
    {
        while (true)
        {
            var battle = _battles.GetOrAdd(zoneUid, uid => new DeadValleyBattle(uid, rules.TeamCount));

            bool over;
            lock (battle)
            {
                over = battle.EndsAt > 0 && battle.EndsAt <= now;
            }

            if (!over)
            {
                return battle;
            }

            _battles.TryUpdate(zoneUid, new DeadValleyBattle(zoneUid, rules.TeamCount), battle);
        }
    }

    /// <summary>The character fights in a battle that passes <paramref name="test"/> (checked under its lock).</summary>
    private bool InBattleOf(long characterId, Func<DeadValleyBattle, bool> test)
    {
        if (!_battleOf.TryGetValue(characterId, out var battle))
        {
            return false;
        }

        lock (battle)
        {
            return test(battle);
        }
    }

    private void DropIfOver(DeadValleyBattle battle)
    {
        lock (battle)
        {
            if (!battle.Active)
            {
                _battles.TryRemove(new KeyValuePair<long, DeadValleyBattle>(battle.ZoneUid, battle));
            }
        }
    }
}
