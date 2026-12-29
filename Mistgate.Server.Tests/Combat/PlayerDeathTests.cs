using Mistgate.Game.Buffs;
using Mistgate.Game.Combat;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Combat.Spawning;
using Mistgate.Game.World;
using Mistgate.Protocol;
using Mistgate.Server.Tests.Buffs;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Combat;

/// <summary>
/// PlayerDeathRegistry: GAME_CLIENT_DIE with the stage's REVIVAL cost and delay, KeepType_Die 0 buffs removed and the
/// monsters after the player dropping their pending strike. The zone is a stand-alone one, so no world tick touches it.
/// </summary>
public sealed class PlayerDeathTests : IAsyncLifetime
{
    /// <summary>A field stage whose REVIVAL row has an immediate revival cost.</summary>
    private const int FieldStage = 101003010;

    private readonly Zone _zone = new(77_001, FieldStage);

    private TestServer _server = null!;

    private TestClient _client = null!;

    private PlayerEntity _victim = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _client = _server.Connect(await _server.CreateCharacterAsync());
        _victim = new PlayerEntity
        {
            Session = _client.Session,
            CharacterId = _client.CharacterId,
            ZoneUid = _zone.Uid,
            Name = "Victim",
        };
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private MonsterEntity AddMonster(ulong uid, long targetCharacterId)
    {
        var monster = new MonsterEntity
        {
            Uid = uid,
            ZoneUid = _zone.Uid,
            Template = TestMonsters.Template(),
            Spawn = new MonsterSpawnPoint(1, 1, 0, 0, 0, 0, 1, TimeSpan.Zero, "test"),
            Home = new(),
            Hp = 100,
            TargetCharacterId = targetCharacterId,
            StrikeAt = DateTime.UtcNow.AddSeconds(1),
        };
        _zone.Monsters[uid] = monster;

        return monster;
    }

    private Task KillAsync(MonsterEntity killer)
    {
        return _server.Get<PlayerDeathRegistry>().PlayerDiedAsync(_zone, _victim, killer);
    }

    [GameDataFact]
    public async Task Death_to_a_monster_tells_the_client_who_killed_it_and_what_revival_costs()
    {
        var revival = TestServer.Data.Table("REVIVAL").Find("StageId", FieldStage);

        // Skipped when the tables are not populated.
        if (revival is null) return;

        var killer = AddMonster(9_001, _client.CharacterId);

        await KillAsync(killer);

        var die = Assert.Single(_client.Received<_packet_game_client_die>(PacketType.GameClientDie));
        Assert.Equal(EntityTypes.Monster, die.AttackerType);
        Assert.Equal(killer.Uid, die.AttackerUid);
        Assert.Equal(killer.MonsterId, die.AttackerTid);
        Assert.Equal((uint)revival.Int("ImmediateCostType"), die.RevivalCostType);
        Assert.Equal((ulong)revival.Long("ImmediateCostValue"), die.RevivalCostValue);
        Assert.Equal((ulong)revival.Int("SafetyDelayTime") * 1000, die.RevivalDelayMs);
    }

    [GameDataFact]
    public async Task Monsters_after_the_dead_player_drop_their_pending_strike_and_others_keep_theirs()
    {
        var killer = AddMonster(9_001, _client.CharacterId);
        var chaser = AddMonster(9_002, _client.CharacterId);
        var bystander = AddMonster(9_003, _client.CharacterId + 1000);

        await KillAsync(killer);

        Assert.Null(killer.StrikeAt);
        Assert.Null(chaser.StrikeAt);
        Assert.NotNull(bystander.StrikeAt);
    }

    [GameDataFact]
    public async Task Death_removes_the_buffs_not_kept_on_death()
    {
        var state = _server.Get<BuffStateRegistry>();
        var key = BuffRegistry.Player(_client.CharacterId);
        var holder = state.Holder(key);
        BuffTestDefs.Put(holder, BuffTestDefs.Def(501));
        BuffTestDefs.Put(holder, BuffTestDefs.Def(502) with { KeepOnDie = true });

        await KillAsync(AddMonster(9_001, _client.CharacterId));

        Assert.False(state.Has(key, 501));
        Assert.True(state.Has(key, 502));
    }

    [GameDataFact]
    public async Task Death_to_something_other_than_a_monster_names_the_attacker_without_a_monster_id()
    {
        const ulong attackerUid = 4242;

        await _server.Get<PlayerDeathRegistry>().PlayerDiedAsync(_zone, _victim, EntityTypes.User, attackerUid);

        var die = Assert.Single(_client.Received<_packet_game_client_die>(PacketType.GameClientDie));
        Assert.Equal(EntityTypes.User, die.AttackerType);
        Assert.Equal(attackerUid, die.AttackerUid);
        Assert.Equal(0, die.AttackerTid);
    }
}
