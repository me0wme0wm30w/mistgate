using Mistgate.Game.Combat.Passives;
using Mistgate.Game.Stats;
using Mistgate.Game.World;

namespace Mistgate.Game.Combat.Pvp;

/// <summary>
/// Player -> player damage: the <see cref="PvpDamageFormula"/> roll with the SYSTEM_DATA constants in force (PvP amplify
/// clamp), then the attacker's triggered passives as for monster hits, with the target counted as a character (on attack
/// character passives fire, on attack monster ones do not).
/// </summary>
public sealed class PvpDamageRegistry(CombatConstantsRegistry constants, PlayerDamageRegistry damage)
{
    public PlayerHit Resolve(
        PlayerStrike strike,
        PlayerEntity victim,
        CharacterStats? victimStats,
        TargetFacts facts,
        PvpTargetTraits traits,
        DateTime now,
        Random random)
    {
        // Blind on the attacker: every hit misses
        if (strike.Blind)
        {
            return new PlayerHit(DamageRoll.Miss, []);
        }

        var roll = PvpDamageFormula.PlayerVsPlayer(
            constants.Current,
            random,
            damage.RollStats(strike),
            strike.FallbackAttack,
            strike.Damage,
            victimStats,
            victim.MaxHp,
            traits);

        var attacker = strike.Attacker.Position;
        var distance = PlanarMath.Dist(attacker, victim.Position);
        var target = new AttackTrigger(false, false, victim.Hp, victim.MaxHp, distance, facts.Buffs.Ids)
        {
            TargetIsCharacter = true,
            TargetIndex = facts.Index,
            TargetControl = facts.Control,
            TargetBuffs = facts.Buffs,
            FromBehind = AttackConditions.IsBehind(victim.Position.X, victim.Position.Y, victim.Degree, attacker.X, attacker.Y),
        };

        return damage.WithPassives(strike, roll, target, now, random);
    }
}
