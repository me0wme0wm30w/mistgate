using Mistgate.Config;
using Mistgate.Game.Combat.Spawning;
using Mistgate.Game.DeadValley;
using Mistgate.Game.Objects;
using Mistgate.Game.World;
using Mistgate.Protocol;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.DeadValley;

/// <summary>
/// The Dead Valley appearance schedule on the real tables: bosses at their map markers by size, the moments with their
/// notices and minimap icons, Cintamani Stones on the stone spots and their replacement, nothing else spawning in the
/// valley, and fighters appearing with their team.
/// </summary>
public sealed class DeadValleyWaveTests : IAsyncLifetime
{
    private const int SmallBossWave = 660, MediumBossWave = 450, LargeBossWave = 210, LightningWave = 480;

    private TestServer _server = null!;

    private TestClient _first = null!;

    private Zone _zone = null!;

    private int _infoId;

    private bool _populated;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _first = _server.Connect(await _server.CreateCharacterAsync(classId: 1));

        var rules = _server.Get<DeadValleyRulesRegistry>();
        _populated = rules.Info is not null && _server.Get<DeadValleyWaveRulesRegistry>().StoneSpots.Count > 0;
        _infoId = rules.Info?.Int("InfoId") ?? 0;
        _zone = _server.Get<WorldService>().CreateInstanceZone(88_201, rules.StageId);
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private DeadValleyWave Wave(int remaining) =>
        _server.Get<DeadValleyWaveRulesRegistry>().Waves(_infoId).Single(wave => wave.RemainingSeconds == remaining);

    private List<int> MonsterIds() => _zone.Monsters.Values.Where(monster => !monster.Dead).Select(monster => monster.MonsterId).ToList();

    private int Stones() => MonsterIds().Count(id => id is >= 1440001 and <= 1440004);

    [GameDataFact]
    public void The_bosses_come_by_size_at_their_markers_with_their_notices()
    {
        if (!_populated) return;

        Assert.Equal([1410001, 1410002, 1410003, 1410004, 1410005], Wave(SmallBossWave).Bosses.Select(boss => boss.MonsterId).Order());
        Assert.Equal([1420001, 1420002, 1420003, 1420004, 1420005], Wave(MediumBossWave).Bosses.Select(boss => boss.MonsterId).Order());
        Assert.Equal([1430001], Wave(LargeBossWave).Bosses.Select(boss => boss.MonsterId));

        Assert.Equal([1290146, 1290147, 1290148], new[] { SmallBossWave, MediumBossWave, LargeBossWave }.Select(at => Wave(at).MessageId));
        Assert.Equal(1290154, Wave(LightningWave).MessageId);
        Assert.Empty(Wave(LightningWave).Bosses);

        Assert.Equal(75, _server.Get<DeadValleyWaveRulesRegistry>().StoneSpots.Count);
    }

    [GameDataFact]
    public async Task A_running_battle_gets_its_stones_then_each_moment_once()
    {
        if (!_populated) return;

        await DeadValleyEntry.EnterAsync(_server, _first, _zone, 1);
        var battle = _server.Get<DeadValleyBattleRegistry>().Battles.Single(battle => battle.ZoneUid == _zone.Uid);
        var waves = _server.Get<DeadValleyWaveRegistry>();

        await waves.TickAsync(battle.EndsAt - 700);

        Assert.Equal(75, MonsterIds().Count);
        Assert.All(MonsterIds(), id => Assert.InRange(id, 1440001, 1440004));

        await waves.TickAsync(battle.EndsAt - SmallBossWave);
        await waves.TickAsync(battle.EndsAt - SmallBossWave + 1);

        Assert.Equal(5, MonsterIds().Count(id => id / 10 == 141000));
        var notice = Assert.Single(_first.Received<GAME_CLIENT_SYSTEM_MESSAGE>(PacketType.GameClientSystemMessage));
        Assert.Equal(1290146, notice.MessageStringId);
        var icon = Assert.Single(_first.Received<GAME_CLIENT_MINIMAP_OBJECT_ADD>(PacketType.GameClientMinimapObjectAdd));
        Assert.Equal([Wave(SmallBossWave).RowId], icon.ObjectIdList);
    }

    [GameDataFact]
    public async Task A_destroyed_stone_is_replaced_after_the_respawn_time()
    {
        if (!_populated) return;

        await DeadValleyEntry.EnterAsync(_server, _first, _zone, 1);
        var battle = _server.Get<DeadValleyBattleRegistry>().Battles.Single(battle => battle.ZoneUid == _zone.Uid);
        var waves = _server.Get<DeadValleyWaveRegistry>();
        var start = battle.EndsAt - 700;
        await waves.TickAsync(start);

        var stone = _zone.Monsters.Values.First();
        stone.Hp = 0;
        stone.DiedAt = DateTimeOffset.FromUnixTimeSeconds(start).UtcDateTime;
        var respawn = _server.Get<ServerConfig>().DeadValleyStoneRespawnSeconds;

        await waves.TickAsync(start + respawn - 1);
        Assert.Equal(74, Stones());

        await waves.TickAsync(start + respawn);
        Assert.Equal(75, Stones());
        Assert.DoesNotContain(stone.Uid, _zone.Monsters.Keys);
    }

    [GameDataFact]
    public void Nothing_else_spawns_in_the_valley()
    {
        if (!_populated) return;

        _server.Get<MonsterSpawnRegistry>().SpawnZone(_zone);

        Assert.Empty(_zone.Monsters);
        Assert.Empty(_server.Get<WorldObjectRegistry>().SpawnsFor(_zone.StageId));
    }

    [GameDataFact]
    public async Task A_fighter_appears_with_its_team_and_bead_level_until_its_battle_is_over()
    {
        if (!_populated) return;

        var player = await DeadValleyEntry.EnterAsync(_server, _first, _zone, 1);

        var (id, message) = player.AppearPacket();
        var appear = Assert.IsType<_packet_s_appearUser_dead_valley>(message);
        Assert.Equal(PacketType.PacketSAppearUserDeadValley, id);
        Assert.Equal(_server.Get<DeadValleyBattleRegistry>().Fighter(player.CharacterId)!.Team, appear.PartyHeaderType);
        Assert.Equal((ulong)player.CharacterId, appear.PacketSAppearUser.Uid);

        _server.Get<DeadValleyBattleRegistry>().Finish(player.CharacterId);

        Assert.Equal(PacketType.GameClientAppearUser, player.AppearPacket().Id);
    }

    [GameDataFact]
    public void The_minimap_shows_the_moments_already_reached()
    {
        if (!_populated) return;

        var waves = _server.Get<DeadValleyWaveRegistry>();

        Assert.Empty(waves.PlacedIcons(_infoId, 700));
        Assert.Equal([Wave(SmallBossWave).RowId], waves.PlacedIcons(_infoId, SmallBossWave));
        Assert.Equal(5, waves.PlacedIcons(_infoId, 0).Count());
    }
}
