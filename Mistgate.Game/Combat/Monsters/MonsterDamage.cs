
namespace Mistgate.Game.Combat.Monsters;

/// <summary>Applies damage dealt by a player (hit, reflect, buff) to a monster.</summary>
public static class MonsterDamage
{
    /// <summary>Apply a player's hit. Killed is true only for the hit that killed the monster.</summary>
    public static DamageResult Apply(MonsterEntity monster, long characterId, long amount, bool critical)
    {
        lock (monster)
        {
            if (monster.Dead)
            {
                return new DamageResult(0, 0, false, false);
            }

            // an invulnerable monster takes nothing and keeps its health
            if (monster.Spawn.Invulnerable)
            {
                return new DamageResult(0, monster.Hp, false, false);
            }

            monster.Hp = (int)Math.Max(0, monster.Hp - amount);
            monster.DamageBy[characterId] = monster.DamageBy.GetValueOrDefault(characterId) + amount;

            if (monster.Hp == 0)
            {
                monster.DiedAt = DateTime.UtcNow;
                monster.KilledBy = characterId;
                monster.TargetCharacterId = 0;
                monster.StrikeAt = null;
                monster.Fsm = FsmState.Dead;
                monster.State = MonsterActionState.Die;

                return new DamageResult(amount, 0, critical, true);
            }

            if (monster.TargetCharacterId == 0 && monster.Fsm != FsmState.ComeBack)
            {
                monster.TargetCharacterId = characterId;
            }

            monster.Struck = true;

            return new DamageResult(amount, monster.Hp, critical, false);
        }
    }
}
