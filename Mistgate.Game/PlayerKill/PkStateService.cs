using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.PlayerKill;
using Mistgate.Game.Buffs;
using Mistgate.Game.Characters;
using Mistgate.Game.Combat;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.World;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.PlayerKill;

/// <summary>
/// A character's PK standing: alignment points (CharacterProfile.AlignmentPoints, clamped to the PK_GRADE ranges), the
/// grade they give (name colour, GAME_CLIENT_PK_GRADE_UPDATE to the zone, the grade's standing debuff on chaotic grades,
/// GAME_CLIENT_PK_POINT to the owner), the aggressor mark (GAME_CLIENT_PK_ASSAULT to the zone when it starts; it survives
/// warps), the wanted state, and the PK mode in force on entering a zone.
/// Monster kills move the points by the killer's grade PkMonsterKillPoint when the monster is not too far below it.
/// </summary>
public sealed class PkStateService(
    GameDbContext db,
    ProfileService profiles,
    PvpRulesRegistry rules,
    PvpRulesService pvp,
    PkAggressorRegistry aggressors,
    BuffRegistry buffs,
    WorldService world)
{
    /// <summary>GAME_CLIENT_PK_INFORM_MODIRY_WANTED_STATE: the character is on the wanted list.</summary>
    public const uint WantedState = 1;

    /// <summary>GAME_CLIENT_PK_INFORM_MODIRY_WANTED_STATE: the character is no longer on the wanted list.</summary>
    public const uint NotWantedState = 0;

    /// <summary>
    /// A player about to enter a zone: its grade (name colour), its aggressor mark (it survives warps) and its bounty, so
    /// the appear others receive shows them.
    /// </summary>
    public async Task PrepareAsync(PlayerEntity player)
    {
        player.PkGrade = await GradeOfAsync(player.CharacterId);
        player.AggressorUntil = aggressors.Until(player.CharacterId, DateTime.UtcNow) ?? default;
        player.WantedUntil = await WantedUntilAsync(player.CharacterId);
    }

    /// <summary>The player entered <paramref name="zone"/>: GAME_CLIENT_PK_MODE with the mode in force there.</summary>
    public async Task OnEnteredAsync(PlayerEntity player, Zone zone)
    {
        var mode = await pvp.ModeInForceAsync(zone, player);

        await player.SendToAsync(PacketType.GameClientPkMode, new GAME_CLIENT_PK_MODE { PkMode = mode });
    }

    /// <summary>The player's mode in force changed (a duel started or ended): GAME_CLIENT_PK_MODE again.</summary>
    public async Task RefreshModeAsync(PlayerEntity player)
    {
        if (world.ZoneOf(player) is { } zone)
        {
            await OnEnteredAsync(player, zone);
        }
    }

    /// <summary>
    /// The bounties on <paramref name="characterId"/> changed (one was put on it, paid out or expired): when online its
    /// appear shows whether it is wanted and it and the players around it are told
    /// (GAME_CLIENT_PK_INFORM_MODIRY_WANTED_STATE, <see cref="WantedState"/> or <see cref="NotWantedState"/>).
    /// </summary>
    public async Task RefreshWantedAsync(long characterId)
    {
        if (world.Find(characterId) is not { } target)
        {
            return;
        }

        target.WantedUntil = await WantedUntilAsync(characterId);

        var inform = new GAME_CLIENT_PK_INFORM_MODIRY_WANTED_STATE
        {
            TargetUid = (ulong)characterId,
            WantedState = target.WantedUntil > DateTime.UtcNow ? WantedState : NotWantedState,
        };
        await target.SendToAsync(PacketType.GameClientPkInformModiryWantedState, inform);
        await world.BroadcastAsync(target, PacketType.GameClientPkInformModiryWantedState, inform);
    }

    public async Task<int> GradeOfAsync(long characterId)
    {
        var profile = await profiles.FindAsync(characterId);

        return rules.GradeOf(profile?.AlignmentPoints ?? 0);
    }

    public bool IsChaotic(int grade) => rules.IsChaotic(grade);

    /// <summary>End of the latest live bounty on the character (default when none).</summary>
    public async Task<DateTime> WantedUntilAsync(long characterId)
    {
        var now = DateTime.UtcNow;
        var ends = await db.Set<PlayerKillWanted>()
            .Where(wanted => wanted.TargetId == characterId && wanted.EndsAt > now)
            .Select(wanted => (DateTime?)wanted.EndsAt)
            .MaxAsync();

        return ends ?? default;
    }

    /// <summary>The attacker hit an innocent player: mark (or renew) it as aggressor; the zone sees the mark start.</summary>
    public async Task MarkAggressorAsync(Zone zone, PlayerEntity attacker, PlayerEntity victim)
    {
        var now = DateTime.UtcNow;
        var wasMarked = aggressors.IsAggressor(attacker.CharacterId, now);

        var until = aggressors.Mark(attacker.CharacterId, victim.CharacterId, now);
        attacker.AggressorUntil = until;

        if (wasMarked)
        {
            return;
        }

        var assault = new _packet_s_pk_assault
        {
            Uid = (ulong)attacker.CharacterId,
            Assault = 1,
            EndTime = new DateTimeOffset(until, TimeSpan.Zero).ToUnixTimeSeconds(),
        };

        await zone.SendAllAsync(PacketType.GameClientPkAssault, assault);
    }

    /// <summary>
    /// Move the player's alignment points by <paramref name="delta"/>; returns the new points. A grade change swaps the
    /// grade debuff and is shown to the zone.
    /// </summary>
    public async Task<int> AddPointsAsync(Zone zone, PlayerEntity player, int delta)
    {
        var profile = await profiles.GetAsync(player.CharacterId);
        var points = rules.ClampPoints((long)profile.AlignmentPoints + delta);
        if (points == profile.AlignmentPoints)
        {
            return points;
        }

        var oldGrade = rules.GradeOf(profile.AlignmentPoints);
        profile.AlignmentPoints = points;
        await profiles.SaveAsync();

        await player.SendToAsync(PacketType.GameClientPkPoint, new _packet_s_pk_point { PkPoint = points });

        var grade = rules.GradeOf(points);
        player.PkGrade = grade;
        if (grade != oldGrade)
        {
            await ChangeGradeAsync(zone, player, oldGrade, grade);
        }

        return points;
    }

    /// <summary>The daily kill counter of the killer and death counter of the victim.</summary>
    public async Task CountKillAsync(long killerId, long victimId)
    {
        (await profiles.GetAsync(killerId)).DailyKillCount++;
        (await profiles.GetAsync(victimId)).DailyDeathCount++;

        await profiles.SaveAsync();
    }

    /// <summary>A monster kill: the killer's grade PkMonsterKillPoint, unless the monster is too far below the killer.</summary>
    public async Task OnMonsterKilledAsync(Zone zone, PlayerEntity killer, MonsterEntity monster)
    {
        if (monster.Template.Level + rules.MonsterKillLevelGap < killer.Level)
        {
            return;
        }

        var points = rules.Grade(killer.PkGrade)?.MonsterKillPoints ?? 0;
        if (points != 0)
        {
            await AddPointsAsync(zone, killer, points);
        }
    }

    private async Task ChangeGradeAsync(Zone zone, PlayerEntity player, int oldGrade, int grade)
    {
        var key = BuffRegistry.Player(player.CharacterId);

        if (rules.Grade(oldGrade) is { GradeBuffId: > 0 } old)
        {
            await buffs.DetachAsync(key, old.GradeBuffId);
        }

        if (rules.Grade(grade) is { GradeBuffId: > 0 } current)
        {
            await buffs.AttachAsync(key, current.GradeBuffId, roll: false);
        }

        var update = new _packet_s_pk_grade_update { Uid = (ulong)player.CharacterId, PkGrade = grade };
        await zone.SendAllAsync(PacketType.GameClientPkGradeUpdate, update);
    }
}
