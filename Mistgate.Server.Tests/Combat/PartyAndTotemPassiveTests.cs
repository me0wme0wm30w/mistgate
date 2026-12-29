using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Mistgate.Game.Buffs;
using Mistgate.Game.Combat;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Combat.Passives;
using Mistgate.Game.Combat.Spawning;
using Mistgate.Game.Combat.Totems;
using Mistgate.Game.Party;
using Mistgate.Game.Runtime;
using Mistgate.Game.Stats;
using Mistgate.Game.World;
using Mistgate.Protocol;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Combat;

/// <summary>
/// Passives that reach beyond the fight: PartyBuffLink and BuffTargetType 3 / 4 (the owner's nearby party members), and
/// SpecialAbilityType 4 totems / ground effects (raised by a passive, striking monsters around them with the owner's stats,
/// sparing players the PvP rules protect, healing the owner, leaving when their time runs out).
/// </summary>
public sealed class PartyAndTotemPassiveTests : IAsyncLifetime
{
    private const int FieldStage = 101003010;

    /// <summary>"Upon attacking, 15 % chance to increase nearby party members' CRIT ATK DMG" (BuffLink = PartyBuffLink).</summary>
    private const int PartyCritPassive = 208121;

    private const int PartyCritBuff = 10004121;

    /// <summary>"Upon a CRIT attack, deal {1} % of PHYS ATK / Spell ATK to nearby enemies" (raises totems 400003 / 400004).</summary>
    private const int BlastPassive = 210101;

    /// <summary>"Upon a hit, create a Ground Effect that recovers Max HP" (ground 400006 heals its owner with 10007017).</summary>
    private const int GroundPassive = 210171;

    private const int GroundTotem = 400006;
    private const int GroundHealBuff = 10007017;
    private const int HealthyHp = 1_000_000;

    private TestServer _server = null!;
    private TestClient _owner = null!;
    private TestClient _member = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _owner = _server.Connect(await _server.CreateCharacterAsync(level: 50));
        _member = _server.Connect(await _server.CreateCharacterAsync(level: 50));

        await _owner.EnterWorldAsync(FieldStage, 0, 0);
        await _member.EnterWorldAsync(FieldStage, 100, 0);

        foreach (var player in new[] { Player(_owner), Player(_member) })
        {
            player.Hp = HealthyHp;
            player.MaxHp = HealthyHp;
        }
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private Zone Zone => _server.Get<WorldService>().ZoneFor(FieldStage);

    private PlayerEntity Player(TestClient client) => _server.Get<WorldService>().Find(client.CharacterId)!;

    private static ConditionalPassive Row(int passiveId) =>
        PassiveRows.Triggered(new StatTableRegistry(TestServer.Data).PassiveRow(passiveId)!, passiveId, 1);

    private bool Has(TestClient client, int buffId) => _server.Get<BuffRegistry>().Has(BuffRegistry.Player(client.CharacterId), buffId);

    private async Task FormPartyAsync()
    {
        var parties = _server.Get<PartyRegistry>();
        var party = parties.Create(Member(_owner), new _party_attribute(), null)!;
        await parties.JoinAsync(party, Member(_member));
    }

    private static PartyMember Member(TestClient client) =>
        new() { CharacterId = client.CharacterId, Session = client.Session, Name = $"T{client.CharacterId}" };

    private MonsterEntity AddMonster(ulong uid, float x, float y)
    {
        var monster = new MonsterEntity
        {
            Uid = uid,
            ZoneUid = Zone.Uid,
            Template = TestMonsters.Template(maxHp: HealthyHp),
            Spawn = new MonsterSpawnPoint(1, 1, x, y, 0, 0, 1, TimeSpan.Zero, "test"),
            Home = new(),
            Position = new _vector3 { X = x, Y = y },
            Hp = HealthyHp,
        };
        Zone.Monsters[uid] = monster;

        return monster;
    }

    /// <summary>The owner's stats as the buff loop remembers them: an accuracy that cannot miss.</summary>
    private void GiveOwnerStats()
    {
        var all = new Dictionary<int, long> { [StatusId.PhysicalAttack] = 2000, [StatusId.Accuracy] = 100_000 };
        _server.Get<BuffRegistry>().RememberStats(_owner.CharacterId, new CharacterStats(1, 50, all, 0));
    }

    private PassiveTotemRegistry ManualTotems()
    {
        var services = _server.Services;

        return new PassiveTotemRegistry(
            services.GetRequiredService<StatTableRegistry>(),
            services.GetRequiredService<WorldService>(),
            services.GetRequiredService<IServiceScopeFactory>(),
            services.GetRequiredService<ServerDrainRegistry>(),
            services.GetRequiredService<TimeProvider>(),
            NullLogger<PassiveTotemRegistry>.Instance);
    }

    [GameDataFact]
    public async Task A_party_buff_link_reaches_the_owner_and_its_nearby_party()
    {
        await FormPartyAsync();
        var monster = AddMonster(870_001, 0, 200);

        await _server.Get<PassiveEffectRegistry>().ApplyAsync(Player(_owner), monster, [Row(PartyCritPassive)]);

        Assert.True(Has(_owner, PartyCritBuff));
        Assert.True(Has(_member, PartyCritBuff));
    }

    [GameDataFact]
    public async Task Without_a_party_the_party_buff_stays_with_the_owner()
    {
        var monster = AddMonster(870_002, 0, 200);

        await _server.Get<PassiveEffectRegistry>().ApplyAsync(Player(_owner), monster, [Row(PartyCritPassive)]);

        Assert.True(Has(_owner, PartyCritBuff));
        Assert.False(Has(_member, PartyCritBuff));
    }

    [GameDataFact]
    public async Task Buff_target_type_three_skips_the_owner_and_four_includes_it()
    {
        await FormPartyAsync();
        var othersOnly = new ConditionalPassive(1, 1, 4, 135, 0, 0, 100, 0, PartyCritBuff, []) { BuffTargetType = 3 };

        await _server.Get<PassiveEffectRegistry>().ApplyAsync(Player(_owner), [othersOnly]);

        Assert.False(Has(_owner, PartyCritBuff));
        Assert.True(Has(_member, PartyCritBuff));
    }

    [GameDataFact]
    public void A_raise_attack_reads_its_totem_lifetime_target_and_chain()
    {
        var plan = ManualTotems().Plan(271000103)!;

        Assert.Equal(400004, plan.TotemId);
        Assert.Equal(1.5f, plan.Lifetime);
        Assert.True(plan.AtTarget);
        Assert.Equal([271000104], plan.Steps.Select(step => step.AttackId));
        Assert.Equal(0.2f, plan.Steps[0].Offset);
    }

    [GameDataFact]
    public async Task A_blast_totem_strikes_the_monsters_around_it_and_spares_protected_players()
    {
        GiveOwnerStats();
        var totems = ManualTotems();
        var near = AddMonster(870_003, 0, 300);
        var far = AddMonster(870_004, 0, 5000);

        await totems.RaiseAsync(Player(_owner), Row(BlastPassive), near.Position);
        await totems.StepAsync(DateTime.UtcNow.AddSeconds(1));

        // judged on the damage the monsters record and the member's own struck packets: the zone's own monsters may move,
        // heal or fight meanwhile
        var hitsOnMember = _member.Received<_packet_s_struck>(PacketType.GameClientStruck)
            .Where(hit => hit.AttackerType == EntityTypes.User && hit.Attacker == (ulong)_owner.CharacterId);
        Assert.True(near.DamageBy.GetValueOrDefault(_owner.CharacterId) > 0);
        Assert.False(far.DamageBy.ContainsKey(_owner.CharacterId));
        Assert.Empty(hitsOnMember);
        Assert.NotEmpty(_owner.Received<_packet_s_appear_totem>(PacketType.GameClientAppearTotem));
        Assert.NotEmpty(_owner.Received<_packet_s_attack_totem>(PacketType.GameClientAttackTotem));
    }

    [GameDataFact]
    public async Task A_ground_effect_heals_its_owner_and_leaves_when_its_time_is_up()
    {
        GiveOwnerStats();
        var totems = ManualTotems();

        await totems.RaiseAsync(Player(_owner), Row(GroundPassive), null);
        Assert.Equal(2, totems.Live.Count);
        var ground = totems.Live.Single(totem => totem.Plan.TotemId == GroundTotem);
        await totems.StepAsync(DateTime.UtcNow.AddSeconds(0.6));

        Assert.True(Has(_owner, GroundHealBuff));
        Assert.Contains(AoiKey.Of(ground), Zone.Objects.Keys);

        await totems.StepAsync(DateTime.UtcNow.AddSeconds(ground.Plan.Lifetime + 1));

        Assert.Empty(totems.Live);
        Assert.DoesNotContain(AoiKey.Of(ground), Zone.Objects.Keys);
    }

    [GameDataFact]
    public void A_totem_without_an_attack_delay_runs_its_chain_once()
    {
        var plan = ManualTotems().Plan(271000103)!;

        Assert.Equal(0f, plan.RepeatSeconds);
        Assert.Single(plan.Schedule());
    }

    [GameDataFact]
    public async Task A_dead_owner_s_totem_strikes_nothing()
    {
        GiveOwnerStats();
        var totems = ManualTotems();
        var near = AddMonster(870_005, 0, 300);

        await totems.RaiseAsync(Player(_owner), Row(BlastPassive), near.Position);
        Player(_owner).Hp = 0;
        await totems.StepAsync(DateTime.UtcNow.AddSeconds(1));

        Assert.False(near.DamageBy.ContainsKey(_owner.CharacterId));
    }

    [GameDataFact]
    public async Task Draining_the_server_ends_every_totem_without_a_strike()
    {
        GiveOwnerStats();
        var totems = ManualTotems();
        var near = AddMonster(870_006, 0, 300);

        await totems.RaiseAsync(Player(_owner), Row(BlastPassive), near.Position);
        await _server.Get<ServerDrainRegistry>().BeginAsync();
        await totems.StepAsync(DateTime.UtcNow.AddSeconds(1));

        Assert.Empty(totems.Live);
        Assert.False(near.DamageBy.ContainsKey(_owner.CharacterId));
    }
}
