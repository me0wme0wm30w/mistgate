using Mistgate.Game.Combat.Monsters;

namespace Mistgate.Game.Runtime;

/// <summary>A boss fight in progress: the boss's health and the damage each character dealt to it.</summary>
public sealed record MonsterProgress(int Hp, Dictionary<long, long> DamageBy)
{
    public static MonsterProgress Of(MonsterEntity monster)
    {
        lock (monster)
        {
            return new MonsterProgress(monster.Hp, new Dictionary<long, long>(monster.DamageBy));
        }
    }

    /// <summary>Give a monster placed again after a restart the health and damage it had.</summary>
    public void ApplyTo(MonsterEntity monster)
    {
        lock (monster)
        {
            monster.Hp = Math.Clamp(Hp, 1, monster.MaxHp);

            foreach (var (characterId, damage) in DamageBy)
            {
                monster.DamageBy[characterId] = damage;
            }
        }
    }
}
