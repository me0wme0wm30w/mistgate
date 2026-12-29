using Microsoft.Extensions.Logging.Abstractions;
using Mistgate.Game.DeadValley;
using Mistgate.Game.GuildWars;
using Mistgate.Game.Instances;
using Mistgate.Game.World;
using Mistgate.Net;
using Mistgate.Net.Crypto;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Runtime;

/// <summary>
/// Battles and dungeons across a restart: a Dead Valley fighter keeps its team and points, a reopened guild war battle
/// takes over its saved standing, a called-off cycle stays called off and a dungeon instance waits for its members
/// with its original time limit.
/// </summary>
public sealed class BattleRestartTests : IAsyncLifetime
{
    private const int FieldStage = 101003010;

    private TestServer _server = null!;

    private TestServer? _restarted;

    public async Task InitializeAsync() => _server = await TestServer.StartAsync();

    public async Task DisposeAsync()
    {
        if (_restarted is not null)
        {
            await _restarted.DisposeAsync();
        }

        await _server.DisposeAsync();
    }

    private static PlayerEntity Player(long characterId) => new()
    {
        Session = new Session(new MemoryStream(), "Test", "test", new PacketCipherKey(new byte[16]), NullLogger.Instance),
        CharacterId = characterId,
        ZoneUid = 900,
        Name = $"P{characterId}",
        ClassId = 2,
    };

    private static GuildWarBattle Battle(TestServer server) => new()
    {
        Id = server.Get<GuildWarRegistry>().NewBattleId(),
        Kind = GuildWarKind.Siege,
        SiteId = 10101,
        Round = 1,
        Cycle = 20261201,
        StageId = FieldStage,
        Zone = server.Get<WorldService>().ZoneFor(0, FieldStage),
        Phase = GuildWarPhase.Battle,
    };

    [GameDataFact]
    public async Task A_dead_valley_fighter_carries_on_with_its_team_and_points()
    {
        var zone = new Zone(900, FieldStage);
        var battles = _server.Get<DeadValleyBattleRegistry>();
        await battles.JoinAsync(zone, Player(1));
        await battles.JoinAsync(zone, Player(2));
        battles.Fighter(2)!.Score = 320;
        battles.Fighter(2)!.Kills = 3;

        _restarted = await _server.SaveAndRestartAsync();

        var restored = _restarted.Get<DeadValleyBattleRegistry>();
        Assert.Equal(320, restored.Fighter(2)!.Score);
        Assert.Null(restored.Fighter(2)!.Player);

        await restored.JoinAsync(zone, Player(2));
        var fighter = restored.Fighter(2)!;
        Assert.Equal(2, fighter.Team);
        Assert.Equal(3, fighter.Kills);
        Assert.NotNull(fighter.Player);
        Assert.Equal("P2", restored.Finish(2)!.Teams.SelectMany(team => team.PlayerResultList).First().NickName);
    }

    [GameDataFact]
    public async Task A_reopened_war_battle_takes_over_its_saved_standing()
    {
        var battle = Battle(_server);
        battle.Guilds[100] = 1;
        battle.Guilds[200] = 2;
        battle.AddScore(100, 40);
        battle.User(7, "Fighter", 100).Add(2, 1, 0, 1000);
        _server.Get<GuildWarRegistry>().Add(battle);

        _restarted = await _server.SaveAndRestartAsync();

        var reopened = Battle(_restarted);
        _restarted.Get<GuildWarRegistry>().Add(reopened);
        Assert.Equal(40, reopened.GuildScore[100]);
        Assert.Equal(2, reopened.CampOf(200));
        Assert.Equal(3u, reopened.Users[7].Total);
        Assert.Empty(_restarted.Get<GuildWarRegistry>().Capture().Battles.Where(saved => saved.Matches(reopened)).Skip(1));
    }

    [GameDataFact]
    public async Task A_called_off_war_cycle_stays_called_off()
    {
        var registry = _server.Get<GuildWarRegistry>();
        var site = registry.Sites.First(candidate => candidate.Kind == GuildWarKind.Siege);
        registry.Cancel(registry.Current(site) with { Phase = GuildWarPhase.Battle, Cycle = 777 });

        _restarted = await _server.SaveAndRestartAsync();

        var cancelled = _restarted.Get<GuildWarRegistry>().Capture().Cancelled;
        Assert.Contains((GuildWarKind.Siege, site.SiteId, 777L), cancelled);
    }

    [GameDataFact]
    public async Task A_dungeon_instance_waits_for_its_members_with_its_time_limit()
    {
        var dungeonId = TestServer.Data.Table("INSTANCE_DUNGEON_INFO").Rows
            .Select(row => row.Int("DungeonId"))
            .First(id => _server.Get<InstanceDefRegistry>().Find(id) is not null);
        var instances = _server.Get<InstanceRegistry>();
        var instance = instances.Create(_server.Get<InstanceDefRegistry>().Find(dungeonId)!, partyUid: 12);
        instances.Assign(31, instance);
        instance.Cleared = true;

        _restarted = await _server.SaveAndRestartAsync();

        var restored = _restarted.Get<InstanceRegistry>().Of(31);
        Assert.NotNull(restored);
        Assert.Equal(instance.Uid, restored.Uid);
        Assert.Equal(instance.EndsAt, restored.EndsAt);
        Assert.Equal(12, restored.PartyUid);
        Assert.True(restored.Cleared);
        Assert.NotNull(_restarted.Get<WorldService>().FindZone(instance.Uid));
        Assert.NotEqual(instance.Uid, _restarted.Get<InstanceRegistry>().Create(restored.Def).Uid);
    }
}
