using Mistgate.Game.Buffs;
using Mistgate.Game.Combat;
using Mistgate.Game.DeadValley;
using Mistgate.Game.Objects;
using Mistgate.Game.Rewards;
using Mistgate.Game.World;
using Mistgate.GameData;
using Mistgate.Protocol;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.DeadValley;

/// <summary>
/// Stat beads on the real tables: valley monsters dropping them, absorbing one (points, stat buff level, the battle told),
/// the max-level refusal, a death losing bead levels that fall as beads, and the kill notices.
/// </summary>
public sealed class DeadValleyBeadTests : IAsyncLifetime
{
    private const int CintamaniStone = 1440001;
    private const int AttackBeadGrade3 = 360000003, AttackBeadGrade4 = 360000004, AttackBeadGrade5 = 360000005;
    private const int DefenseBeadGrade5 = 360000010;
    private const int AttackBuff = 1030101;

    private TestServer _server = null!;

    private TestClient _first = null!;

    private TestClient _second = null!;

    private Zone _zone = null!;

    private bool _populated;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _first = _server.Connect(await _server.CreateCharacterAsync(classId: 1));
        _second = _server.Connect(await _server.CreateCharacterAsync(classId: 3));

        var rules = _server.Get<DeadValleyRulesRegistry>();
        _populated = rules.Info is not null && _server.Get<DeadValleyBeadRulesRegistry>().Beads.Count > 0;
        _zone = new Zone(88_101, rules.StageId);
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private int BuffLevel(long characterId, int buffId) =>
        _server.Get<BuffLevelRegistry>().Level(BuffRegistry.Player(characterId), buffId);

    private List<WorldObject> ObjectsOnGround() => _zone.Objects.Values.OfType<WorldObject>().ToList();

    [GameDataFact]
    public async Task A_valley_monster_drops_stat_beads_around_its_death_spot()
    {
        if (!_populated) return;

        var boxes = _server.Get<RewardBoxDropRegistry>();
        var beadRules = _server.Get<DeadValleyBeadRulesRegistry>();
        var at = new _vector3 { X = 1000, Y = 4000, Z = 390 };

        var dropped = await boxes.DropAsync(_zone, CintamaniStone, at);

        Assert.NotEmpty(boxes.Groups(CintamaniStone));
        Assert.Equal(2, dropped.Count);
        Assert.All(dropped, bead =>
        {
            Assert.NotNull(beadRules.Bead(bead.ObjectId));
            Assert.InRange(PlanarMath.Dist(bead.Position, at), 0, 500.5f);
            Assert.True(bead.ExpiresAtMs > WorldObjectRegistry.NowMs);
        });
        Assert.Equal(2, ObjectsOnGround().Count);
    }

    [GameDataFact]
    public async Task Absorbing_a_bead_scores_raises_its_stat_buff_and_tells_the_battle()
    {
        if (!_populated) return;

        var first = await DeadValleyEntry.EnterAsync(_server, _first, _zone, 1);
        await DeadValleyEntry.EnterAsync(_server, _second, _zone, 3);
        var battles = _server.Get<DeadValleyBattleRegistry>();

        await battles.OnObjectUsedAsync(first, AttackBeadGrade3);

        Assert.Equal(75, battles.Fighter(first.CharacterId)!.Score);
        Assert.Equal(3, BuffLevel(first.CharacterId, AttackBuff));

        var info = _second.Received<GAME_CLIENT_DEADVALLEY_BUFF_INFO>(PacketType.GameClientDeadvalleyBuffInfo)[^1];
        Assert.Equal((ulong)first.CharacterId, info.CharUid);
        Assert.Equal(3, info.BuffLv);
        Assert.False(info.IsGetMaxLv);
    }

    [GameDataFact]
    public async Task A_stat_buff_stops_at_its_highest_level_and_further_beads_are_refused()
    {
        if (!_populated) return;

        var first = await DeadValleyEntry.EnterAsync(_server, _first, _zone, 1);
        var battles = _server.Get<DeadValleyBattleRegistry>();
        var beads = _server.Get<DeadValleyBeadRegistry>();

        await battles.OnObjectUsedAsync(first, AttackBeadGrade5);
        await battles.OnObjectUsedAsync(first, AttackBeadGrade3);
        await battles.OnObjectUsedAsync(first, AttackBeadGrade4);

        Assert.Equal(10, BuffLevel(first.CharacterId, AttackBuff));
        Assert.True(_first.Received<GAME_CLIENT_DEADVALLEY_BUFF_INFO>(PacketType.GameClientDeadvalleyBuffInfo)[^1].IsGetMaxLv);

        Assert.True(await beads.RefuseMaxedAsync(first, AttackBeadGrade3));
        Assert.False(await beads.RefuseMaxedAsync(first, DefenseBeadGrade5));

        var notice = _first.Received<GAME_CLIENT_SYSTEM_MESSAGE>(PacketType.GameClientSystemMessage)[^1];
        Assert.Equal(DeadValleyBeadRegistry.MaxStackMessage, notice.MessageStringId);
    }

    [GameDataFact]
    public async Task A_killed_fighter_loses_bead_levels_that_fall_as_a_bead_and_the_battle_hears_of_the_kill()
    {
        if (!_populated) return;

        var first = await DeadValleyEntry.EnterAsync(_server, _first, _zone, 1);
        var second = await DeadValleyEntry.EnterAsync(_server, _second, _zone, 3);
        var battles = _server.Get<DeadValleyBattleRegistry>();
        var beads = _server.Get<DeadValleyBeadRegistry>();

        await battles.OnObjectUsedAsync(second, AttackBeadGrade5);
        await battles.OnObjectUsedAsync(second, DefenseBeadGrade5);

        await battles.OnPlayerDiedAsync(_zone, second, EntityTypes.User, (ulong)first.CharacterId);

        var lost = _second.Received<GAME_CLIENT_DEADVALLEY_PLAYER_BUFF_INFO>(PacketType.GameClientDeadvalleyPlayerBuffInfo);
        Assert.Equal(3, Assert.Single(lost).DropBuffInfos.Sum(info => info.Lv));
        Assert.Equal(7, beads.Level(second.CharacterId));

        var bead = Assert.Single(ObjectsOnGround());
        Assert.Equal((second.Position.X, second.Position.Y), (bead.Position.X, bead.Position.Y));

        var killerNotice = _first.Received<GAME_CLIENT_SYSTEM_MESSAGE>(PacketType.GameClientSystemMessage)[^1];
        Assert.Equal(DeadValleyKillFeed.YouDefeated, killerNotice.MessageStringId);
        Assert.Equal([second.Name], killerNotice.MessageArg);

        var victimNotice = _second.Received<GAME_CLIENT_SYSTEM_MESSAGE>(PacketType.GameClientSystemMessage)[^1];
        Assert.Equal(DeadValleyKillFeed.AllyKilled, victimNotice.MessageStringId);
        Assert.Equal([second.Name, first.Name], victimNotice.MessageArg);
    }

    [GameDataFact]
    public async Task A_fighter_without_bead_levels_drops_the_static_bead()
    {
        if (!_populated) return;

        await DeadValleyEntry.EnterAsync(_server, _first, _zone, 1);
        var second = await DeadValleyEntry.EnterAsync(_server, _second, _zone, 3);

        await _server.Get<DeadValleyBattleRegistry>().OnPlayerDiedAsync(_zone, second, EntityTypes.Monster, 1);

        var bead = Assert.Single(ObjectsOnGround());
        var staticDrops = RewardIds(_server.Get<DeadValleyRulesRegistry>().Setting!, "Lose_Buff_StaticDrop");
        Assert.Contains(bead.ObjectId, staticDrops);
        Assert.Empty(_second.Received<GAME_CLIENT_DEADVALLEY_PLAYER_BUFF_INFO>(PacketType.GameClientDeadvalleyPlayerBuffInfo));
    }

    private static List<int> RewardIds(CsvRow row, string column) =>
        RewardService.Longs(row, column).Select(id => (int)id).ToList();
}
