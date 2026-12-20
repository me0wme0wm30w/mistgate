using Mistgate.Game.Combat;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Stats;
using Mistgate.Game.World;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.Buffs;

/// <summary>
/// BUFF.BuffAttackID -> BUFF_ATTACK (once on attach for Instant buffs, every second for Periodic ones): ImpactType 0 hits the
/// buff holder itself (stuns / knock-downs carried by a buff), ImpactType 2 hits up to TargetValue enemies within
/// AttackDistanceMax of it. Damage = owner ATK x (MulDamage + MagicDamage) / 10000 + AddDamage + AddMagicDamage; crowd control
/// CrowdControlType / CrowdControlTime. GAME_CLIENT_BUFF_ATTACK (holder) + GAME_CLIENT_BUFF_ATTACK_STRUCK per target.
/// </summary>
public sealed class BuffAttackRegistry(
    BuffDataRegistry defs,
    BuffStateRegistry state,
    WorldService world,
    VitalsRegenRegistry vitals,
    BuffAbsorbRegistry absorb,
    BuffKillRegistry kills,
    PlayerDeathRegistry deaths)
{
    private const long RatioDenominator = 10000;

    /// <summary>BUFF_ATTACK.ImpactType that hits the enemies around the holder instead of the holder itself.</summary>
    private const int ImpactTypeArea = 2;

    /// <summary>CrowdControlType 11: terrify, which holds the target without taking it out of action.</summary>
    private const int TerrifyControl = 11;

    public async Task BuffAttackAsync(AoiKey key, BuffHolder holder, ActiveBuff buff)
    {
        if (buff.Def.BuffAttackId <= 0 || world.FindZone(holder.ZoneUid) is not { } zone)
        {
            return;
        }

        if (defs.BuffAttack(buff.Def.BuffAttackId) is not { } attackRow)
        {
            return;
        }

        var holderPosition = key.EntityType == EntityTypes.User
            ? world.Find((long)key.Uid)?.Position
            : zone.Monsters.GetValueOrDefault(key.Uid)?.Position;
        if (holderPosition is null)
        {
            return;
        }

        var targets = TargetsOf(key, zone, attackRow, holderPosition);

        var attack = new GAME_CLIENT_BUFF_ATTACK
        {
            EntityType = key.EntityType,
            EntityUid = key.Uid,
            BuffAttackId = buff.Def.BuffAttackId,
        };
        await zone.SendAllAsync(PacketType.GameClientBuffAttack, attack);

        var damageRatio = attackRow.Long("MulDamage") + attackRow.Long("MagicDamage");
        var damage = Math.Max(0, buff.OwnerAttack) * damageRatio / RatioDenominator
                     + attackRow.Long("AddDamage")
                     + attackRow.Long("AddMagicDamage");

        foreach (var target in targets)
        {
            await HitAsync(zone, buff, attackRow, target, damage);
        }
    }

    /// <summary>
    /// ImpactType 2: the nearest enemies within AttackDistanceMax (up to TargetValue); else the holder itself.
    /// </summary>
    private static List<AoiKey> TargetsOf(AoiKey key, Zone zone, CsvRow attackRow, _vector3 holderPosition)
    {
        var targets = new List<AoiKey>();
        var range = attackRow.Float("AttackDistanceMax");

        if (attackRow.Int("ImpactType") != ImpactTypeArea || range <= 0)
        {
            targets.Add(key);

            return targets;
        }

        var maxTargets = Math.Max(1, attackRow.Int("TargetValue"));
        if (key.EntityType == EntityTypes.User)
        {
            targets.AddRange(NearbyMonsters(zone, holderPosition, range, maxTargets));
        }
        else
        {
            targets.AddRange(NearbyPlayers(zone, holderPosition, range, maxTargets));
        }

        return targets;
    }

    private static IEnumerable<AoiKey> NearbyMonsters(Zone zone, _vector3 center, float range, int maxTargets)
    {
        return zone.Monsters.Values
            .Where(monster => !monster.Dead && MonsterAiRegistry.Dist(monster.Position, center) <= range)
            .OrderBy(monster => MonsterAiRegistry.Dist(monster.Position, center))
            .Take(maxTargets)
            .Select(monster => BuffRegistry.Monster(monster.Uid));
    }

    private static IEnumerable<AoiKey> NearbyPlayers(Zone zone, _vector3 center, float range, int maxTargets)
    {
        return zone.Players.Values
            .Where(player => player.Hp > 0 && MonsterAiRegistry.Dist(player.Position, center) <= range)
            .OrderBy(player => MonsterAiRegistry.Dist(player.Position, center))
            .Take(maxTargets)
            .Select(player => BuffRegistry.Player(player.CharacterId));
    }

    /// <summary>
    /// One target of the buff attack: crowd control, damage through its states, BUFF_ATTACK_STRUCK, death.
    /// </summary>
    private async Task HitAsync(Zone zone, ActiveBuff buff, CsvRow attackRow, AoiKey target, long damage)
    {
        int crowdControlType = attackRow.Int("CrowdControlType");
        var crowdControlTime = attackRow.Float("CrowdControlTime");
        var player = target.EntityType == EntityTypes.User ? world.Find((long)target.Uid) : null;
        var monster = target.EntityType == EntityTypes.Monster ? zone.Monsters.GetValueOrDefault(target.Uid) : null;
        if (player is null && monster is null)
        {
            return;
        }

        var crowdControlled = ApplyCrowdControl(target, crowdControlType, crowdControlTime, monster?.Template.IsBoss == true);

        long dealt;
        int hp;
        PlayerHpLoss loss = default;
        if (player is not null)
        {
            var absorbed = absorb.AbsorbPlayerDamage(target, damage, player.Hp, out _, out var keepsOneHp);
            loss = deaths.TakeDamage(player, absorbed, buff.OwnerType, buff.OwnerUid, keepsOneHp);
            (dealt, hp) = (loss.Shown(absorbed), player.Hp);
        }
        else
        {
            (dealt, hp) = await HitMonsterAsync(zone, buff, target, monster!, damage);
        }

        var struck = new GAME_CLIENT_BUFF_ATTACK_STRUCK
        {
            TargetType = target.EntityType,
            TargetUid = target.Uid,
            AttackerType = buff.OwnerType,
            AttackerUid = buff.OwnerUid,
            BuffAttackId = buff.Def.BuffAttackId,
            Damage = dealt,
            Hp = hp,
            CcType = crowdControlled ? crowdControlType : 0,
            CcTimeMs = crowdControlled ? (int)(crowdControlTime * 1000) : 0,
            Loc = player?.Position ?? monster!.Position,
            ServerTimeMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
        };
        await zone.SendAllAsync(PacketType.GameClientBuffAttackStruck, struck);

        if (monster is not null)
        {
            await zone.SendAllAsync(PacketType.GameClientChangeInfo, monster.ToHpInfo());
        }

        if (player is not null)
        {
            await vitals.PushAsync(player);
            await deaths.AfterDamageAsync(zone, player, loss, buff.OwnerType, buff.OwnerUid);
        }
    }

    /// <summary>
    /// Stun / freeze / knock-down (2 / 4 / 6) take a target that resists nothing out of action (bosses excepted); terrify (11)
    /// only holds it. Returns whether the target was taken out of action.
    /// </summary>
    private bool ApplyCrowdControl(AoiKey target, int crowdControlType, float crowdControlTime, bool boss)
    {
        var crowdControlled = crowdControlType is 2 or 4 or 6
                              && crowdControlTime > 0
                              && !state.HasState(target, BuffEffectId.SuperArmor, BuffEffectId.ImmuneDebuff)
                              && !boss;
        if (crowdControlled)
        {
            state.Disable(target, TimeSpan.FromSeconds(crowdControlTime), crowdControlType);
        }
        else if (crowdControlType == TerrifyControl && crowdControlTime > 0)
        {
            state.MarkControl(target, crowdControlType, TimeSpan.FromSeconds(crowdControlTime));
        }

        return crowdControlled;
    }

    private async Task<(long Dealt, int Hp)> HitMonsterAsync(
        Zone zone,
        ActiveBuff buff,
        AoiKey target,
        MonsterEntity monster,
        long damage)
    {
        var dealt = absorb.AbsorbDamage(target, damage, monster.Hp, out _);
        var ownerCharacterId = buff.OwnerType == EntityTypes.User ? (long)buff.OwnerUid : 0;
        var hit = dealt > 0 ? MonsterDamage.Apply(monster, ownerCharacterId, dealt, false) : default;
        var hp = monster.Hp;

        if (hit.Killed)
        {
            await kills.KilledAsync(zone, monster, ownerCharacterId);
        }

        return (dealt, hp);
    }
}
