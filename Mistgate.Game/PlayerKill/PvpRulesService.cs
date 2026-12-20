using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Characters;
using Mistgate.Domain.Guilds;
using Mistgate.Domain.Social;
using Mistgate.Game.Buffs;
using Mistgate.Game.Combat;
using Mistgate.Game.Party;
using Mistgate.Game.World;
using Mistgate.Game.WorldServers;
using Mistgate.Persistence;

namespace Mistgate.Game.PlayerKill;

/// <summary>
/// Whether one player may hit another and how the hit counts (<see cref="PvpHitKind"/>): both alive in the same zone, the
/// target not invincible, neither of them in a safe area (<see cref="SafeAreaRegistry"/>); then duels, Dead Valley and guild war battlefields (<see cref="PvpArenaRegistry"/>); then the
/// stage (STAGE.PkOnOff, PkOnOffNonPK on a non-PK world) and the attacker's PK mode against the ties between the two
/// (<see cref="PvpRulesRegistry"/>): party, guild, alliance, hostility, the attacker's non-target guilds, friendship,
/// the target's aggressor mark, PK grade and PK protection, server visitors.
/// </summary>
public sealed class PvpRulesService(
    GameDbContext db,
    PvpRulesRegistry rules,
    PvpArenaRegistry arena,
    PartyRegistry parties,
    CombatStateRegistry combat,
    PkAggressorRegistry aggressors,
    BuffRegistry buffs,
    WorldRegistry worlds)
{
    public async Task<PvpHitKind> DecideAsync(Zone zone, PlayerEntity attacker, PlayerEntity target)
    {
        if (!CanMeet(zone, attacker, target))
        {
            return PvpHitKind.Denied;
        }

        // "You cannot attack other players / a target in a safe area": either side inside protects both
        if (rules.InSafeArea(zone.StageId, attacker) || rules.InSafeArea(zone.StageId, target))
        {
            return PvpHitKind.Denied;
        }

        var attackerGuild = await GuildOfAsync(attacker.CharacterId);
        var targetGuild = await GuildOfAsync(target.CharacterId);

        if (arena.Decide(zone, attacker, target, attackerGuild, targetGuild) is { } arenaRule)
        {
            return arenaRule;
        }

        var stage = rules.Stage(zone.StageId);
        var nonPkWorld = worlds.Find(attacker.PlayWorldId)?.NonPlayerKill == true;
        if (!stage.Allows(nonPkWorld))
        {
            return PvpHitKind.Denied;
        }

        // a duelist fights its opponent only; the other forced modes are those of the arenas decided above
        if (ForcedMode(zone, attacker) == PkModes.Duel)
        {
            return PvpHitKind.Denied;
        }

        var mode = rules.Mode(await ModeOfAsync(attacker.CharacterId));
        if (mode is null)
        {
            return PvpHitKind.Denied;
        }

        var relation = await RelationAsync(attacker, target, attackerGuild, targetGuild);

        return rules.Decide(mode, relation, stage.Tendency);
    }

    /// <summary>
    /// The PK mode the player's situation forces (duel, team match, battlefield camp; Locked on a stage without PvP), or
    /// null when the player's own mode applies.
    /// </summary>
    public int? ForcedMode(Zone zone, PlayerEntity player)
    {
        if (arena.ForcedMode(zone, player.CharacterId) is { } forced)
        {
            return forced;
        }

        var nonPkWorld = worlds.Find(player.PlayWorldId)?.NonPlayerKill == true;

        return rules.Stage(zone.StageId).Allows(nonPkWorld) ? null : PkModes.Locked;
    }

    /// <summary>The mode in force for the player: the forced one, else its own.</summary>
    public async Task<int> ModeInForceAsync(Zone zone, PlayerEntity player) =>
        ForcedMode(zone, player) ?? await ModeOfAsync(player.CharacterId);

    /// <summary>The guild of a character (0 = none).</summary>
    public Task<long> GuildOfAsync(long characterId) =>
        db.Set<GuildMember>()
            .Where(member => member.CharacterId == characterId)
            .Select(member => member.GuildId)
            .FirstOrDefaultAsync();

    private bool CanMeet(Zone zone, PlayerEntity attacker, PlayerEntity target) =>
        attacker.CharacterId != target.CharacterId
        && attacker.Hp > 0
        && target.Hp > 0
        && attacker.ZoneUid == zone.Uid
        && target.ZoneUid == zone.Uid
        && !combat.IsInvincible(target.CharacterId);

    private async Task<int> ModeOfAsync(long characterId)
    {
        var mode = await db.Set<CharacterProfile>()
            .Where(profile => profile.CharacterId == characterId)
            .Select(profile => (int?)profile.PlayerKillMode)
            .FirstOrDefaultAsync();

        return mode ?? new CharacterProfile().PlayerKillMode;
    }

    private async Task<PvpRelation> RelationAsync(PlayerEntity attacker, PlayerEntity target, long attackerGuild, long targetGuild)
    {
        var targetKey = BuffRegistry.Player(target.CharacterId);
        var protection = rules.Grades.Select(grade => grade.ProtectionBuffId).Where(buffId => buffId > 0).Distinct();
        var attackerVisitor = attacker.WorldId != attacker.PlayWorldId;
        var targetVisitor = target.WorldId != target.PlayWorldId;

        var relation = new PvpRelation
        {
            SameParty = parties.Of(attacker.CharacterId) is { } party && parties.Of(target.CharacterId)?.Uid == party.Uid,
            Friend = await db.Set<Friendship>()
                .AnyAsync(friend => friend.CharacterId == attacker.CharacterId && friend.FriendId == target.CharacterId),
            TargetAggressor = aggressors.IsAggressor(target.CharacterId, DateTime.UtcNow),
            TargetGrade = target.PkGrade,
            TargetProtected = protection.Any(buffId => buffs.Has(targetKey, buffId)),
            AttackerVisitor = attackerVisitor,
            TargetNative = !targetVisitor,
            TargetVisitorSameWorld = targetVisitor && target.WorldId == attacker.WorldId,
            TargetVisitorOtherWorld = targetVisitor && target.WorldId != attacker.WorldId,
        };

        if (attackerGuild == 0 || targetGuild == 0)
        {
            return relation;
        }

        return relation with
        {
            SameGuild = attackerGuild == targetGuild,
            AlliedGuild = await LinkedAsync(attackerGuild, targetGuild, GuildRelationKind.Alliance, bothWays: true),
            EnemyGuild = await LinkedAsync(attackerGuild, targetGuild, GuildRelationKind.Hostility, bothWays: true),
            ExceptedGuild = combat.NonTargetGuilds(attacker.CharacterId).Contains((ulong)targetGuild)
                            || await LinkedAsync(attackerGuild, targetGuild, GuildRelationKind.ExceptAttack, bothWays: false),
        };
    }

    /// <summary>A live relation of <paramref name="kind"/> from the first guild to the second (or either way).</summary>
    private Task<bool> LinkedAsync(long guildId, long otherGuildId, GuildRelationKind kind, bool bothWays)
    {
        var now = DateTime.UtcNow;

        return db.Set<GuildRelation>().AnyAsync(relation =>
            relation.Kind == kind
            && (relation.ExpiresAt == null || relation.ExpiresAt > now)
            && ((relation.GuildId == guildId && relation.TargetGuildId == otherGuildId)
                || (bothWays && relation.GuildId == otherGuildId && relation.TargetGuildId == guildId)));
    }
}
