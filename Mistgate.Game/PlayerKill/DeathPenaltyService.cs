using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.PlayerKill;
using Mistgate.Game.Buffs;
using Mistgate.Game.Combat;
using Mistgate.Game.Stats;
using Mistgate.Game.World;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.PlayerKill;

/// <summary>
/// What any death costs, by the victim's stage (<see cref="StageDeathRule"/>), whoever the killer:
/// <list type="bullet">
/// <item>experience: <see cref="DeathPenaltyRulesRegistry.ExpLoss"/> of the victim's level, raised for a chaotic grade
/// (PKGradeEXPPenalty), taken from the character and kept as a recoverable death penalty (GAME_CLIENT_DEATH_PENALTY_ADD;
/// the oldest beyond DeathPenalty_EXP_SaveLogMaxCnt are dropped with GAME_CLIENT_DEATH_PENALTY_DEL);</item>
/// <item>Internal Injury: PanaltyBuffCnt stacks of the grade's PanaltyBuffId from PanaltyBuffReqLv;</item>
/// <item>PK_STEAL losses (<see cref="DeathStealService"/>).</item>
/// </list>
/// The results go on the victim's GAME_CLIENT_DIE, followed by GAME_CLIENT_DEATH_PENALTY_INFO.
/// </summary>
public sealed class DeathPenaltyService(
    GameDbContext db,
    DeathPenaltyRulesRegistry rules,
    PvpRulesRegistry grades,
    StatTableRegistry tables,
    BuffRegistry buffs,
    DeathStealService steals,
    PlayerKillService playerKill)
{
    public const int ExpPenaltyType = 1;

    public async Task ApplyAsync(Zone zone, PlayerEntity victim, PlayerEntity? killer, _packet_game_client_die die)
    {
        var stage = rules.Stage(zone.StageId);
        var grade = grades.Grade(victim.PkGrade);

        if (stage.ExpLoss)
        {
            die.PenaltyExp = await LoseExpAsync(zone, victim, grade?.ExpPenaltyPercent ?? 0);
        }

        if (stage.Injury && grade is { InjuryBuffId: > 0 } && victim.Level >= grade.InjuryRequiredLevel)
        {
            await InjureAsync(victim, grade);
            die.DeathPanaltyBuffId = grade.InjuryBuffId;
        }

        await steals.StealAsync(zone, victim, killer, stage, die);

        var open = await playerKill.PenaltiesAsync(victim.CharacterId);
        die.ExpSaveLogCount = open.Count;

        await victim.SendToAsync(PacketType.GameClientDeathPenaltyInfo, await playerKill.InfoAsync(victim.CharacterId, victim.Level));
    }

    /// <summary>Take the experience loss and record it; returns the experience lost.</summary>
    private async Task<long> LoseExpAsync(Zone zone, PlayerEntity victim, int gradePenaltyPercent)
    {
        var character = await db.Characters.FirstOrDefaultAsync(row => row.Id == victim.CharacterId);
        if (character is null)
        {
            return 0;
        }

        var requiredExp = tables.LevelRow(character.ClassId, character.Level)?.Long("ReqExp") ?? 0;
        var loss = rules.ExpLoss(character.Level, requiredExp, character.Exp, gradePenaltyPercent);
        if (loss <= 0)
        {
            return 0;
        }

        character.Exp -= loss;
        var penalty = new DeathPenalty
        {
            CharacterId = character.Id,
            PenaltyType = ExpPenaltyType,
            StageId = zone.StageId,
            X = victim.Position.X,
            Y = victim.Position.Y,
            Z = victim.Position.Z,
            Exp = loss,
            Level = character.Level,
        };
        db.Set<DeathPenalty>().Add(penalty);
        await db.SaveChangesAsync();

        var added = new GAME_CLIENT_DEATH_PENALTY_ADD { DeathPenaltyAdd = playerKill.View(penalty, character.WorldId) };
        await victim.SendToAsync(PacketType.GameClientDeathPenaltyAdd, added);
        await DropOldestAsync(victim);

        return loss;
    }

    /// <summary>Unrecovered losses beyond the kept count go, oldest first.</summary>
    private async Task DropOldestAsync(PlayerEntity victim)
    {
        var open = await playerKill.PenaltiesAsync(victim.CharacterId);
        var surplus = open.Skip(rules.SaveLogMax).ToList();
        if (surplus.Count == 0)
        {
            return;
        }

        db.Set<DeathPenalty>().RemoveRange(surplus);
        await db.SaveChangesAsync();

        foreach (var penalty in surplus)
        {
            var deleted = new GAME_CLIENT_DEATH_PENALTY_DEL { DeathPenaltyUid = (ulong)penalty.Id };
            await victim.SendToAsync(PacketType.GameClientDeathPenaltyDel, deleted);
        }
    }

    private async Task InjureAsync(PlayerEntity victim, PkGradeRule grade)
    {
        var key = BuffRegistry.Player(victim.CharacterId);

        for (var i = 0; i < grade.InjuryStacks; i++)
        {
            await buffs.AttachAsync(key, grade.InjuryBuffId, roll: false);
        }
    }
}
