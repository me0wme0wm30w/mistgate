using Mistgate.Game.Combat;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Stats;
using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.Buffs;

/// <summary>
/// One application of a buff (instant attach or one periodic tick): the 20xx heal / mana / damage-over-time effects on the
/// holder (with the heal boosters and Exhaust), then its BUFF_ATTACK (<see cref="BuffAttackRegistry"/>).
/// </summary>
public sealed class BuffEffectRegistry(
    BuffStateRegistry state,
    WorldService world,
    VitalsRegenRegistry vitals,
    BuffAbsorbRegistry absorb,
    BuffKillRegistry kills,
    BuffAttackRegistry attacks,
    PlayerDeathRegistry deaths)
{
    private const long RatioDenominator = 10000;

    /// <summary>BUFF.BuffUseType of buffs that come from items (potions...).</summary>
    private const int ItemBuffUseType = 2;

    /// <summary>STATUS ids that boost item heals (HP / mana / both) and skill heals.</summary>
    private const int ItemHpHealBoostStatus = 146;
    private const int ItemManaHealBoostStatus = 147;
    private const int ItemHealBoostStatus = 94;
    private const int SkillHealBoostStatus = 148;

    /// <summary>The 20xx effects of the buff, then its BUFF_ATTACK.</summary>
    public async Task ApplyAsync(AoiKey key, BuffHolder holder, ActiveBuff buff)
    {
        await ApplyEffectsAsync(key, holder, buff);
        await attacks.BuffAttackAsync(key, holder, buff);
    }

    /// <summary>Apply the 20xx effects of a buff once (instant attach or one periodic tick).</summary>
    private async Task ApplyEffectsAsync(AoiKey key, BuffHolder holder, ActiveBuff buff)
    {
        var player = key.EntityType == EntityTypes.User ? world.Find((long)key.Uid) : null;
        var monster = key.EntityType == EntityTypes.Monster
            ? world.FindZone(holder.ZoneUid)?.Monsters.GetValueOrDefault(key.Uid)
            : null;
        if (player is null && monster is null)
        {
            return;
        }

        var (heal, mana, damage) = Amounts(buff, player, monster);
        if (heal == 0 && mana == 0 && damage == 0)
        {
            return;
        }

        (heal, mana) = Boosted(key, buff, player, heal, mana);

        if (player is not null)
        {
            await ApplyToPlayerAsync(player, buff, heal, mana, damage);
        }
        else
        {
            await ApplyToMonsterAsync(monster!, buff, heal, damage);
        }
    }

    /// <summary>Raw heal / mana / damage of the buff's 20xx effects on the holder.</summary>
    private (long Heal, long Mana, long Damage) Amounts(ActiveBuff buff, PlayerEntity? player, MonsterEntity? monster)
    {
        long heal = 0;
        long mana = 0;
        long damage = 0;
        long maxHp = player?.MaxHp ?? monster!.MaxHp;
        long currentHp = player?.Hp ?? monster!.Hp;
        long maxMana = player is null ? 0 : vitals.Find(player.CharacterId)?.MaxMana ?? 0;
        long ownerAttack = Math.Max(1, buff.OwnerAttack);

        foreach (var effect in buff.Def.Effects.Where(effect => effect.Type == BuffIndexType.Effect))
        {
            var value = buff.ValueOf(effect);

            switch (effect.Index)
            {
                case BuffEffectId.HealHp or BuffEffectId.HealVitality:
                    heal += value;
                    break;

                case BuffEffectId.HealHpRatio or BuffEffectId.HealVitalityRatio or BuffEffectId.HealVitalityRatio2:
                    heal += maxHp * value / RatioDenominator;
                    break;

                case BuffEffectId.HealAttackRatio:
                    heal += ownerAttack * value / RatioDenominator;
                    break;

                case BuffEffectId.HealMana:
                    mana += value;
                    break;

                case BuffEffectId.HealManaRatio:
                    mana += maxMana * value / RatioDenominator;
                    break;

                case BuffEffectId.DotAttackRatio or BuffEffectId.DotBleed or BuffEffectId.DotPoison or BuffEffectId.DotBurn:
                    damage += ownerAttack * value / RatioDenominator;
                    break;

                case BuffEffectId.DotCurrentHp when buff.Def.Kind == BuffKind.Periodic:
                    damage += currentHp * value / RatioDenominator;
                    break;

                case BuffEffectId.DotFlat:
                    damage += value;
                    break;
            }
        }

        return (heal, mana, damage);
    }

    /// <summary>
    /// Boosters: item heals (BuffUseType 2) STATUS 146/147 + 94, skill heals 148; Exhaust (4001) cuts recovery.
    /// </summary>
    private (long Heal, long Mana) Boosted(AoiKey key, ActiveBuff buff, PlayerEntity? player, long heal, long mana)
    {
        if (player is not null && state.LastStats(player.CharacterId) is { } stats)
        {
            if (buff.Def.UseType == ItemBuffUseType)
            {
                long itemBoost = stats.Get(ItemHealBoostStatus);
                heal = heal * (RatioDenominator + stats.Get(ItemHpHealBoostStatus) + itemBoost) / RatioDenominator;
                mana = mana * (RatioDenominator + stats.Get(ItemManaHealBoostStatus) + itemBoost) / RatioDenominator;
            }
            else
            {
                heal = heal * (RatioDenominator + stats.Get(SkillHealBoostStatus)) / RatioDenominator;
            }
        }

        if ((heal > 0 || mana > 0) && state.HasState(key, BuffEffectId.Exhaust))
        {
            var cut = state.StateValue(key, BuffEffectId.Exhaust);
            var keep = cut <= 0 ? 0 : Math.Max(0, RatioDenominator - cut);
            heal = heal * keep / RatioDenominator;
            mana = mana * keep / RatioDenominator;
        }

        return (heal, mana);
    }

    private async Task ApplyToPlayerAsync(PlayerEntity player, ActiveBuff buff, long heal, long mana, long damage)
    {
        if (player.Hp <= 0)
        {
            return;
        }

        var key = BuffRegistry.Player(player.CharacterId);
        var keepsOneHp = false;
        if (damage > 0)
        {
            damage = absorb.AbsorbPlayerDamage(key, damage, player.Hp, out _, out keepsOneHp);
        }

        var net = damage - heal;
        var loss = deaths.TakeDamage(player, net, buff.OwnerType, buff.OwnerUid, keepsOneHp);
        var hp = net < 0 ? player.Heal(-net) : player.Hp;

        if (mana != 0)
        {
            vitals.AddMana(player.CharacterId, (int)Math.Clamp(mana, int.MinValue, int.MaxValue));
        }

        if (damage > 0 && world.ZoneOf(player) is { } zone)
        {
            var struck = new _packet_s_struck
            {
                Type = EntityTypes.User,
                Uid = (ulong)player.CharacterId,
                Skillid = 0,
                AttackerType = buff.OwnerType,
                Attacker = buff.OwnerUid,
                Loc = player.Position,
                Damage = damage,
                Hp = hp,
                ServerTimeMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
            };
            await zone.SendAllAsync(PacketType.GameClientStruck, struck);
        }

        await vitals.PushAsync(player);

        if (world.ZoneOf(player) is { } deathZone)
        {
            await deaths.AfterDamageAsync(deathZone, player, loss, buff.OwnerType, buff.OwnerUid);
        }
    }

    private async Task ApplyToMonsterAsync(MonsterEntity monster, ActiveBuff buff, long heal, long damage)
    {
        if (world.FindZone(monster.ZoneUid) is not { } zone || monster.Dead)
        {
            return;
        }

        var key = BuffRegistry.Monster(monster.Uid);
        if (heal > 0)
        {
            lock (monster)
            {
                monster.Hp = (int)Math.Min(monster.MaxHp, monster.Hp + heal);
            }
        }

        if (damage <= 0)
        {
            await SendMonsterHpAsync(zone, monster);

            return;
        }

        damage = absorb.AbsorbDamage(key, damage, monster.Hp, out _);
        if (damage <= 0)
        {
            return;
        }

        var ownerCharacterId = buff.OwnerType == EntityTypes.User ? (long)buff.OwnerUid : 0;
        var hit = MonsterDamage.Apply(monster, ownerCharacterId, damage, false);
        if (hit.Damage <= 0)
        {
            return;
        }

        var struck = new _packet_s_struck
        {
            Type = EntityTypes.Monster,
            Uid = monster.Uid,
            Skillid = 0,
            AttackerType = buff.OwnerType,
            Attacker = buff.OwnerUid,
            Loc = monster.Position,
            Damage = hit.Damage,
            Hp = hit.Hp,
            ServerTimeMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
        };
        await zone.SendAllAsync(PacketType.GameClientStruck, struck);
        await SendMonsterHpAsync(zone, monster);

        if (hit.Killed)
        {
            await kills.KilledAsync(zone, monster, ownerCharacterId);
        }
    }

    private static Task SendMonsterHpAsync(Zone zone, MonsterEntity monster) =>
        zone.SendAllAsync(PacketType.GameClientChangeInfo, monster.ToHpInfo());
}
