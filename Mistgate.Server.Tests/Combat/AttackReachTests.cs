using Mistgate.Domain.Skills;
using Mistgate.Game.Buffs;
using Mistgate.Game.Combat;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Combat.Spawning;
using Mistgate.Game.Stats;
using Mistgate.Game.World;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Skill;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;
using static Mistgate.Server.Tests.Buffs.BuffTestDefs;

namespace Mistgate.Server.Tests.Combat;

/// <summary>
/// What one attack step may hit, through CLIENT_GAME_ATTACK with real SKILL_ATTACK rows of the Archer: at most the row's
/// TargetValue targets (1 for a single-target attack), each within the row's reach (TargetDistanceMax /
/// AttackDistanceMax plus its move and a latency allowance) of the attacker's server position. The packet's start point
/// is taken only near the server position.
/// </summary>
public sealed class AttackReachTests : IAsyncLifetime
{
    private const int FieldStage = 101003010;
    private const int Archer = 2;

    /// <summary>An Archer skill whose first step (210101) hits one target (TargetValue 1) up to 1500 away.</summary>
    private const int SingleTargetSkill = 2101;

    private const int SingleTargetAttack = 210101;

    /// <summary>The Archer's first normal attack (2001001): up to 5 targets, 1500 away.</summary>
    private const int NormalAttack = 20010;

    private const int NormalAttackRow = 2001001;
    private const int NormalAttackTargets = 5;

    private TestServer _server = null!;
    private TestClient _archer = null!;
    private Zone _zone = null!;
    private ulong _nextMonsterUid = 9_100_001;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _archer = _server.Connect(await _server.CreateCharacterAsync(classId: Archer, level: 50));
        await _server.WithDbAsync(db =>
        {
            db.Skills.Add(new CharacterSkill { CharacterId = _archer.CharacterId, SkillIndex = SingleTargetSkill, SkillLevel = 1 });

            return db.SaveChangesAsync();
        });

        var world = _server.Get<WorldService>();
        var player = new PlayerEntity
        {
            Session = _archer.Session,
            ZoneUid = 0,
            CharacterId = _archer.CharacterId,
            Name = $"T{_archer.CharacterId}",
            ClassId = Archer,
            Level = 50,
            Hp = 100_000,
            MaxHp = 100_000,
            Position = new _vector3(),
        };
        _zone = world.ZoneFor(FieldStage);
        await world.EnterAsync(player, _zone);
        _archer.ClearSent();
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private PlayerEntity Player => _server.Get<WorldService>().Find(_archer.CharacterId)!;

    private MonsterEntity AddMonster(float x, float y = 0, int dodge = 0)
    {
        var monster = new MonsterEntity
        {
            Uid = _nextMonsterUid++,
            ZoneUid = _zone.Uid,
            Template = TestMonsters.Template(maxHp: 1_000_000, dodge: dodge),
            Spawn = new MonsterSpawnPoint(1, 1, 0, 0, 0, 0, 1, TimeSpan.Zero, "test"),
            Home = new(),
            Hp = 1_000_000,
            Position = new _vector3 { X = x, Y = y },
        };
        _zone.Monsters[monster.Uid] = monster;

        // the archer sees it, so the hits on it reach the archer
        lock (_zone.Aoi)
        {
            _zone.Aoi.ViewOf(_archer.CharacterId).Known.Add(new AoiKey(EntityTypes.Monster, monster.Uid));
        }

        return monster;
    }

    private Task AttackAsync(int skillId, int attackId, IEnumerable<MonsterEntity> targets, _vector3? start = null)
    {
        var request = new _packet_c_attack
        {
            Skill = skillId,
            AttackId = attackId,
            CurSkillStep = 1,
            LocStart = start ?? new _vector3(),
        };
        request.Targets.AddRange(targets.Select(monster => new _attack_target_info
        {
            Targettype = EntityTypes.Monster,
            Targetid = monster.Uid,
        }));

        return _archer.SendAsync<AttackHandler>(request);
    }

    /// <summary>The monsters the attack struck (a miss is a strike with damage 0).</summary>
    private HashSet<ulong> Struck() =>
        _archer.Received<_packet_s_struck>(PacketType.GameClientStruck)
            .Where(struck => struck.AttackerType == EntityTypes.User && struck.Attacker == (ulong)_archer.CharacterId)
            .Select(struck => struck.Uid)
            .ToHashSet();

    [GameDataFact]
    public async Task Every_hit_sends_the_monster_hp_that_moves_its_hp_bar()
    {
        var monster = AddMonster(300);

        await AttackAsync(SingleTargetSkill, SingleTargetAttack, [monster]);

        var struck = Assert.Single(_archer.Received<_packet_s_struck>(PacketType.GameClientStruck));
        var hp = Assert.Single(_archer.Received<_packet_s_change_info>(PacketType.GameClientChangeInfo)
            .Where(info => info.Type == EntityTypes.Monster && info.Uid == monster.Uid));
        Assert.Equal((uint)struck.Hp, hp.Hp);
        Assert.Equal((uint)monster.MaxHp, hp.MaxHp);
    }

    [GameDataFact]
    public async Task Reflected_damage_sends_the_attacker_the_hp_it_leaves()
    {
        // a monster that cannot dodge: the one attack the cooldown allows lands
        var monster = AddMonster(300, dodge: -1_000_000);
        var ricochet = Def(9_005, time: 600, effects: State(BuffEffectId.Reflect, 10_000));
        Put(_server.Get<BuffStateRegistry>().Holder(BuffRegistry.Monster(monster.Uid)), ricochet, now: DateTime.UtcNow);

        await AttackAsync(NormalAttack, NormalAttackRow, [monster]);

        Assert.True(Player.Hp < Player.MaxHp);
        var hp = _archer.Received<_packet_s_change_info>(PacketType.GameClientChangeInfo)
            .Last(info => info.Type == EntityTypes.User && info.Uid == (ulong)_archer.CharacterId);
        Assert.Equal((uint)Player.Hp, hp.Hp);
    }

    [GameDataFact]
    public async Task The_rage_an_attack_gains_is_sent_with_the_attack()
    {
        CharacterStats? stats = null;
        await _archer.RunAsync<CharacterStatsService>(async (service, _) => stats = await service.ComputeAsync(_archer.CharacterId));
        var vitals = _server.Get<VitalsRegenRegistry>();
        vitals.Update(_archer.CharacterId, stats!, mana: 0, vigor: 0, stageId: FieldStage);
        Assert.True(vitals.Find(_archer.CharacterId)!.MaxRage > 0);

        await AttackAsync(NormalAttack, NormalAttackRow, [AddMonster(300)]);

        var rage = vitals.Find(_archer.CharacterId)!.Rage;
        Assert.True(rage > 0);
        var info = _archer.Received<_packet_s_change_info>(PacketType.GameClientChangeInfo)
            .Last(info => info.Type == EntityTypes.User && info.Uid == (ulong)_archer.CharacterId);
        Assert.Equal((uint)rage, info.Rage);
    }

    [GameDataFact]
    public async Task A_single_target_attack_hits_one_target_whatever_the_packet_lists()
    {
        var monsters = new[] { AddMonster(300), AddMonster(300, 100), AddMonster(300, -100) };

        await AttackAsync(SingleTargetSkill, SingleTargetAttack, monsters);

        Assert.Equal([monsters[0].Uid], Struck());
    }

    [GameDataFact]
    public async Task An_area_attack_hits_at_most_its_target_value()
    {
        var monsters = Enumerable.Range(0, NormalAttackTargets + 2).Select(index => AddMonster(300, index * 10)).ToList();

        await AttackAsync(NormalAttack, NormalAttackRow, monsters);

        Assert.Equal(monsters.Take(NormalAttackTargets).Select(monster => monster.Uid).ToHashSet(), Struck());
    }

    [GameDataFact]
    public async Task A_target_beyond_the_reach_of_the_attack_is_not_hit()
    {
        var near = AddMonster(1400);
        var far = AddMonster(2400);

        await AttackAsync(NormalAttack, NormalAttackRow, [far, near]);

        Assert.Equal([near.Uid], Struck());
    }

    [GameDataFact]
    public async Task A_start_point_far_from_the_server_position_is_not_taken()
    {
        var faraway = AddMonster(5000);

        await AttackAsync(NormalAttack, NormalAttackRow, [faraway], new _vector3 { X = 4900 });

        Assert.Equal(0, Player.Position.X);
        Assert.Empty(Struck());
    }

    [GameDataFact]
    public async Task A_start_point_near_the_server_position_is_taken()
    {
        await AttackAsync(NormalAttack, NormalAttackRow, [], new _vector3 { X = 100 });

        Assert.Equal(100, Player.Position.X);
    }
}
