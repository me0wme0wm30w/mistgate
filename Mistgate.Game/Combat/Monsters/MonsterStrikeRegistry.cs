using Google.Protobuf;
using Mistgate.Game.Buffs;
using Mistgate.Game.Combat.Passives;
using Mistgate.Game.Rolls;
using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.Combat.Monsters;

/// <summary>
/// Monster attacks: the rotation (NormalAttackCntMin..Max normal attacks, then a MonAttack skill weighted by
/// AttackRate_&lt;hp phase&gt;), the ATTACK_NPC wind-up and the impact on the player (damage formula, the victim's buff
/// states, Ricochet back to the monster, crowd control, the SKILL_ATTACK buffs of the attack and the victim's defensive
/// triggered passives, <see cref="PlayerDefenseRegistry"/>).
/// </summary>
public sealed class MonsterStrikeRegistry(
    CombatStateRegistry combat,
    BuffStateRegistry buffState,
    BuffAbsorbRegistry absorb,
    BuffDataRegistry buffData,
    PlayerCombatProfileRegistry profiles,
    CombatConstantsRegistry constants,
    PlayerDefenseRegistry defense,
    BuffAttachRegistry buffAttach)
{
    private const int LastHpPhase = 3;
    private const float DefaultImpactSeconds = 0.4f;
    private const float DefaultAnimationSeconds = 1.5f;

    /// <summary>Extra reach on top of the attack range, so a victim stepping back during the wind-up is still hit.</summary>
    private const float StrikeReachSlack = 300;

    /// <summary>NormalAttackCnt normal hits, then one skill weighted by the AttackRate column of the current HP phase.</summary>
    public static MonsterAttack? PickAttack(MonsterEntity monster, MonsterAttack[] normals, MonsterAttack[] skills, int[][] rates)
    {
        if (skills.Length == 0 || monster.NormalsLeft > 0)
        {
            monster.NormalsLeft--;

            return normals.Length > 0 ? normals[Random.Shared.Next(normals.Length)] : skills.FirstOrDefault();
        }

        monster.NormalsLeft = MonsterRolls.NormalBurst(monster.Template);

        // above 75 % HP -> phase 0 ... below 25 % -> phase 3
        var phase = Math.Clamp(LastHpPhase - (int)(monster.Hp * 4L / Math.Max(1, monster.MaxHp)), 0, LastHpPhase);
        var weights = UsableRates(rates[phase], skills.Length)
                      ?? UsableRates(rates[0], skills.Length)
                      ?? skills.Select(_ => 1).ToArray();

        return skills[WeightedRoll.Index(weights, weight => weight, ZeroWeightFallback.First)];
    }

    public static void StartAttack(
        MonsterEntity monster,
        PlayerEntity target,
        MonsterAttack? attack,
        DateTime now,
        List<(PacketType, IMessage)> outbox)
    {
        var template = monster.Template;
        var attackPacket = new _packet_s_attackNpc
        {
            NpcUid = monster.Uid,
            AttackId = attack?.AttackId ?? 0,
            CurPos = monster.Position,
            TargetUid = (ulong)target.CharacterId,
            TargetType = EntityTypes.User,
            DestPos = monster.Position,
            Degree = monster.Degree,
        };
        outbox.Add((PacketType.GameClientAttackNpc, attackPacket));

        var attackDelay = MonsterRolls.Between(template.AttackDelayMin, template.AttackDelayMax);
        monster.StrikeAt = now.AddSeconds(attack?.Impact ?? DefaultImpactSeconds);
        monster.StrikeTarget = target.CharacterId;
        monster.StrikeAttack = attack;
        monster.NextAttackAt = now.AddSeconds((attack?.AniTime ?? DefaultAnimationSeconds) + attackDelay);
    }

    /// <summary>
    /// Resolve the impact of an attack already animated with ATTACK_NPC (caller holds the monster lock). The buffs to attach
    /// and the victim's passives that fired go to <paramref name="aftermath"/> (<see cref="ApplyAftermathAsync"/>). Returns
    /// the player if it died.
    /// </summary>
    public PlayerEntity? StepStrike(
        Zone zone,
        MonsterEntity monster,
        DateTime now,
        List<(PacketType, IMessage)> outbox,
        StrikeAftermath aftermath)
    {
        if (monster.StrikeAt is not { } strikeAt || now < strikeAt)
        {
            return null;
        }

        monster.StrikeAt = null;

        var victim = zone.Players.GetValueOrDefault(monster.StrikeTarget);
        if (victim is not { Hp: > 0 } || !InReach(monster, victim) || combat.IsInvincible(victim.CharacterId))
        {
            return null;
        }

        var monsterKey = BuffRegistry.Monster(monster.Uid);
        var victimKey = BuffRegistry.Player(victim.CharacterId);

        var roll = RollDamage(monster, victim, monsterKey);
        var damage = absorb.AbsorbPlayerDamage(victimKey, roll.Damage, victim.Hp, out var reflected, out var keepsOneHp);
        keepsOneHp |= defense.SurviveFatal(victim, damage, now, Random.Shared, aftermath.VictimProcs) < damage;
        var loss = victim.TakeDamage(damage, keepsOneHp ? 1 : 0);
        damage = loss.Shown(damage);
        aftermath.Victim = victim;
        aftermath.VictimProcs.AddRange(defense.OnStruck(victim, roll, damage, now, Random.Shared));

        var effects = monster.StrikeAttack is { } strikeAttack ? buffData.Attack(strikeAttack.AttackId) : null;
        defense.GainRage(victim, effects, damage);
        var crowdControl = effects is { Disables: true }
                           && damage > 0
                           && !buffState.HasState(victimKey, BuffEffectId.SuperArmor, BuffEffectId.ImmuneDebuff);

        if (crowdControl)
        {
            buffState.Disable(victimKey, TimeSpan.FromSeconds(effects!.CrowdControlTime), effects.CrowdControlType);
        }

        var struck = StruckPacket(monster, victim, damage, roll.Critical, crowdControl ? effects : null);
        outbox.Add((PacketType.GameClientStruck, struck));

        if (reflected > 0)
        {
            Reflect(monster, victim, reflected, outbox, aftermath);
        }

        if (effects is not null)
        {
            QueueAttackBuffs(effects, monsterKey, victimKey, damage, aftermath.Buffs);
        }

        return loss.Killed ? victim : null;
    }

    /// <summary>
    /// After the strike, outside the monster lock: SKILL_ATTACK.Buff of the attack (BuffTarget 1 on the monster itself, else
    /// on the struck player) cast by the monster, then the victim's HP and the buffs of its passives that fired.
    /// </summary>
    public async Task ApplyAftermathAsync(Zone zone, MonsterEntity monster, StrikeAftermath aftermath)
    {
        var attackId = (uint)(monster.StrikeAttack?.AttackId ?? 0);
        var caster = new BuffCaster(EntityTypes.Monster, monster.Uid, monster.Template.Attack, attackId);

        foreach (var (target, buffId) in aftermath.Buffs)
        {
            await buffAttach.AttachAsync(target, buffId, 1, caster, zone.Uid);
        }

        if (aftermath.Victim is { } victim)
        {
            await defense.ApplyAsync(victim, monster, victim.Hp > 0 ? aftermath.VictimProcs : []);
        }
    }

    private static int[]? UsableRates(int[] rates, int skillCount) =>
        rates.Length == skillCount && rates.Sum() > 0 ? rates : null;

    private static bool InReach(MonsterEntity monster, PlayerEntity victim)
    {
        var reach = Math.Max(monster.StrikeAttack?.Range ?? 0, monster.Template.AttackRange) + StrikeReachSlack;
        var longReach = monster.Template.LongAttackRange + StrikeReachSlack;

        return PlanarMath.Dist(monster.Position, victim.Position) <= Math.Max(reach, longReach);
    }

    /// <summary>Blind on the monster makes the attack miss; otherwise the hit roll decides (a miss is a STRUCK with damage 0).</summary>
    private DamageRoll RollDamage(MonsterEntity monster, PlayerEntity victim, AoiKey monsterKey)
    {
        if (buffState.HasState(monsterKey, BuffEffectId.Blind))
        {
            return DamageRoll.Miss;
        }

        return DamageFormula.MonsterVsPlayer(
            constants.Current,
            Random.Shared,
            monster.Template,
            monster.StrikeAttack,
            profiles.Of(victim.CharacterId),
            victim.MaxHp,
            buffState.StatsOf(monsterKey));
    }

    private static _packet_s_struck StruckPacket(
        MonsterEntity monster,
        PlayerEntity victim,
        long damage,
        bool critical,
        SkillAttackEffect? crowdControl)
    {
        return new _packet_s_struck
        {
            Type = EntityTypes.User,
            Uid = (ulong)victim.CharacterId,
            Skillid = monster.StrikeAttack?.AttackId ?? 0,
            AttackerType = EntityTypes.Monster,
            Attacker = monster.Uid,
            Loc = victim.Position,
            Damage = damage,
            Hp = victim.Hp,
            Critical = critical,
            ServerTimeMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            Crowd = crowdControl?.CrowdControlType ?? 0,
            CctimeMs = crowdControl is null ? 0 : (int)(crowdControl.CrowdControlTime * 1000),
        };
    }

    private void QueueAttackBuffs(
        SkillAttackEffect effects,
        AoiKey monsterKey,
        AoiKey victimKey,
        long damage,
        List<(AoiKey Target, int BuffId)> buffOut)
    {
        foreach (var buffId in effects.Buffs)
        {
            var onSelf = buffData.Def(buffId)?.OnSelf == true;

            // debuffs only land with the hit
            if (onSelf || damage > 0)
            {
                buffOut.Add((onSelf ? monsterKey : victimKey, buffId));
            }
        }
    }

    /// <summary>
    /// Ricochet: part of the damage goes back to the monster; when it kills the monster, the reflecting player is its
    /// killer (<see cref="StrikeAftermath.MonsterKilledBy"/>).
    /// </summary>
    private static void Reflect(
        MonsterEntity monster,
        PlayerEntity victim,
        long reflected,
        List<(PacketType, IMessage)> outbox,
        StrikeAftermath aftermath)
    {
        var back = MonsterDamage.Apply(monster, victim.CharacterId, reflected, false);
        if (back.Damage <= 0)
        {
            return;
        }

        if (back.Killed)
        {
            aftermath.MonsterKilledBy = victim.CharacterId;
        }

        outbox.Add((PacketType.GameClientStruck, new _packet_s_struck
        {
            Type = EntityTypes.Monster,
            Uid = monster.Uid,
            AttackerType = EntityTypes.User,
            Attacker = (ulong)victim.CharacterId,
            Loc = monster.Position,
            Damage = back.Damage,
            Hp = back.Hp,
            ServerTimeMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
        }));
        outbox.Add((PacketType.GameClientChangeInfo, monster.ToHpInfo()));
    }
}
