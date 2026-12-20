using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Combat.Spawning;

namespace Mistgate.Server.Tests.Combat;

/// <summary>MonsterTemplate / MonsterEntity builders for the pure combat tests.</summary>
public static class TestMonsters
{
    public static MonsterTemplate Template(
        int grade = 1,
        int maxHp = 10000,
        int patk = 1000,
        int matk = 0,
        int pdef = 0,
        int mdef = 0,
        int accuracy = 0,
        int dodge = 0,
        int critical = 0,
        int avoidCritical = 0,
        int monAttack = 0,
        int monDefense = 0,
        float walk = 120,
        float run = 400)
    {
        return new MonsterTemplate(
            MonsterId: 1,
            Level: 10,
            Grade: grade,
            MaxHp: maxHp,
            PhysicalAttack: patk,
            MagicAttack: matk,
            PhysicalDefense: pdef,
            MagicDefense: mdef,
            Accuracy: accuracy,
            Dodge: dodge,
            Critical: critical,
            AvoidCritical: avoidCritical,
            CriticalOutcome: 0,
            AtkAllDamage: 0,
            DefAllDamage: 0,
            MonAttackDamage: monAttack,
            MonDefense: monDefense,
            DefCriticalOutcome: 0,
            AtkSkillDamage: 0,
            DefSkillDamage: 0,
            Exp: 0,
            DropItemId: 0,
            FsmIndex: 0,
            WalkSpeed: walk,
            RunSpeed: run,
            ViewRange: 1000,
            ActivityRange: 2000,
            ActivityDelayMin: 5,
            ActivityDelayMax: 10,
            AttackRange: 250,
            LongAttackRange: 0,
            AttackDelayMin: 1,
            AttackDelayMax: 2,
            NormalAttackCountMin: 1,
            NormalAttackCountMax: 1,
            NormalAttacks: [],
            SkillAttacks: [],
            SkillRates: [[], [], [], []],
            LongNormalAttacks: [],
            LongSkillAttacks: [],
            LongSkillRates: [[], [], [], []],
            BodyClearSeconds: 3f);
    }

    public static MonsterEntity Entity(MonsterTemplate? template = null)
    {
        return new MonsterEntity
        {
            Uid = 42,
            ZoneUid = 7,
            Template = template ?? Template(),
            Spawn = new MonsterSpawnPoint(1, 1, 0, 0, 0, 0, 1, TimeSpan.Zero, "test"),
            Home = new(),
        };
    }
}
