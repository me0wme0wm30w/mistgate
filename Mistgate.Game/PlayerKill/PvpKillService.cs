using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Guilds;
using Mistgate.Domain.PlayerKill;
using Mistgate.Game.Buffs;
using Mistgate.Game.Combat;
using Mistgate.Game.Duel;
using Mistgate.Game.GuildWars;
using Mistgate.Game.World;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.PlayerKill;

/// <summary>
/// What a player kill leaves behind (PlayerDeathRegistry reports every death to a player, by hit, reflect or DoT):
/// <list type="bullet">
/// <item>a duel ends with the killer as winner, without other consequences;</item>
/// <item>a battlefield kill scores for the guild war (Dead Valley points are counted by the death registry itself);</item>
/// <item>outside duels and battlefields: a kill of a player the killer attacked as aggressor costs the killer's grade
/// GetPkPoint, a kill of a chaotic player earns its PkChaoUserKillPoint (stages counting alignment only); the victim gets
/// its grade's PK protection (experience, injury and steal penalties apply to every death: DeathPenaltyService);</item>
/// <item>outside team fights, both sides get a PK history entry and the daily kill / death counters; everyone gets
/// GAME_CLIENT_PK_WINNER_RESULT / GAME_CLIENT_PK_LOSER_RESULT.</item>
/// </list>
/// </summary>
public sealed class PvpKillService(
    GameDbContext db,
    PkStateService states,
    PvpRulesRegistry rules,
    PvpArenaRegistry arena,
    PkAggressorRegistry aggressors,
    BuffRegistry buffs,
    DuelService duelService,
    GuildWarService guildWars)
{
    public bool InDuel(PlayerEntity first, PlayerEntity second) => duelService.InDuel(first, second);

    public bool IsChaotic(int grade) => states.IsChaotic(grade);

    /// <summary>An aggression on an innocent player (see <see cref="PkStateService.MarkAggressorAsync"/>).</summary>
    public Task MarkAggressorAsync(Zone zone, PlayerEntity attacker, PlayerEntity victim) =>
        states.MarkAggressorAsync(zone, attacker, victim);

    /// <summary>A duel decided: GAME_CLIENT_DUEL_END (winner, loser) to both sides, then their own PK modes again.</summary>
    public Task FinishDuelAsync(PlayerEntity winner, PlayerEntity loser) => duelService.FinishAsync(winner, loser);

    /// <summary>
    /// The victim died to the player <paramref name="killerId"/>. Returns whether it counts as a player kill: false for a
    /// duel and for a kill inside a team fight (an arena rule of <see cref="PvpArenaRegistry"/>: Dead Valley, guild war
    /// battlefields, Arena, Competitive Raid), which leave no PK history and no kill counts, as they cost no alignment.
    /// </summary>
    public async Task<bool> OnKilledAsync(Zone zone, PlayerEntity victim, long killerId)
    {
        if (zone.Players.GetValueOrDefault(killerId) is not { } killer || killer.CharacterId == victim.CharacterId)
        {
            return true;
        }

        if (await duelService.FinishAsync(killer, victim))
        {
            return false;
        }

        await guildWars.OnPlayerKilledAsync(victim, killer);

        var killerGuild = await GuildOfAsync(killer.CharacterId);
        var victimGuild = await GuildOfAsync(victim.CharacterId);
        var teamFight = arena.Decide(zone, killer, victim, killerGuild, victimGuild) is not null;

        // a team-fight kill, or a death inside a safe area (an effect that outlasted the fight), costs nobody anything
        var consequenceFree = teamFight || rules.InSafeArea(zone.StageId, victim);

        var aggression = !consequenceFree && aggressors.Aggressed(killer.CharacterId, victim.CharacterId, DateTime.UtcNow);
        aggressors.Settle(killer.CharacterId, victim.CharacterId);

        var points = consequenceFree ? 0 : AlignmentChange(zone, killer, victim, aggression);
        var killerPoints = await states.AddPointsAsync(zone, killer, points);

        if (!consequenceFree)
        {
            await PenalizeVictimAsync(victim);
        }

        if (!teamFight)
        {
            await RecordAsync(killer, victim, aggression);
        }

        await SendResultsAsync(killer, victim, killerPoints);

        return !teamFight;
    }

    /// <summary>The killer's alignment change: an aggression kill costs, a chaotic victim earns (alignment stages only).</summary>
    private int AlignmentChange(Zone zone, PlayerEntity killer, PlayerEntity victim, bool aggression)
    {
        if (!rules.Stage(zone.StageId).Tendency || rules.Grade(killer.PkGrade) is not { } grade)
        {
            return 0;
        }

        if (aggression)
        {
            return grade.InnocentKillPoints;
        }

        return rules.IsChaotic(victim.PkGrade) ? grade.ChaoticKillPoints : 0;
    }

    /// <summary>PK protection of the victim's grade.</summary>
    private async Task PenalizeVictimAsync(PlayerEntity victim)
    {
        if (rules.Grade(victim.PkGrade) is not { } grade)
        {
            return;
        }

        if (grade.ProtectionBuffId > 0)
        {
            await buffs.AttachAsync(BuffRegistry.Player(victim.CharacterId), grade.ProtectionBuffId, roll: false);
        }
    }

    /// <summary>PK history for both sides and the daily kill / death counters.</summary>
    private async Task RecordAsync(PlayerEntity killer, PlayerEntity victim, bool aggression)
    {
        var characters = await db.Characters
            .AsNoTracking()
            .Where(character => character.Id == killer.CharacterId || character.Id == victim.CharacterId)
            .ToDictionaryAsync(character => character.Id, character => character.CombatPoint);

        db.Set<PlayerKillHistory>().AddRange(
            History(killer, victim, characters.GetValueOrDefault(victim.CharacterId), won: true, aggression),
            History(victim, killer, characters.GetValueOrDefault(killer.CharacterId), won: false, isAggressor: false));

        await db.SaveChangesAsync();

        await states.CountKillAsync(killer.CharacterId, victim.CharacterId);
    }

    private static PlayerKillHistory History(PlayerEntity owner, PlayerEntity opponent, int opponentPower, bool won, bool isAggressor) =>
        new()
        {
            CharacterId = owner.CharacterId,
            OpponentId = opponent.CharacterId,
            OpponentName = opponent.Name,
            OpponentClass = opponent.ClassId,
            OpponentCombatPoint = opponentPower,
            Won = won,
            IsAggressor = isAggressor,
        };

    private static async Task SendResultsAsync(PlayerEntity killer, PlayerEntity victim, int killerPoints)
    {
        var winner = new _packet_s_pk_winner_result
        {
            PkGrade = killer.PkGrade,
            PkPoint = killerPoints,
            TargetUid = (ulong)victim.CharacterId,
        };
        await killer.SendToAsync(PacketType.GameClientPkWinnerResult, winner);

        var loser = new _packet_s_pk_loser_result { TargetUid = (ulong)killer.CharacterId };
        await victim.SendToAsync(PacketType.GameClientPkLoserResult, loser);
    }

    private Task<long> GuildOfAsync(long characterId) =>
        db.Set<GuildMember>()
            .Where(member => member.CharacterId == characterId)
            .Select(member => member.GuildId)
            .FirstOrDefaultAsync();
}
