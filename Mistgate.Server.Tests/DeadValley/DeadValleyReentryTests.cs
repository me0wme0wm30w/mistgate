using Microsoft.Extensions.Logging.Abstractions;
using Mistgate.Domain.Content;
using Mistgate.Game;
using Mistgate.Game.Characters;
using Mistgate.Game.DeadValley;
using Mistgate.Game.Instances;
using Mistgate.Game.World;
using Mistgate.Net;
using Mistgate.Net.Crypto;
using Mistgate.Protocol;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.DeadValley;

/// <summary>
/// The end of a Dead Valley battle in the shared valley zone: entering again after one's battle is over, the result of a
/// fighter finished while away reaching its live session, and the stay of a fighter finished while away being ended.
/// </summary>
public sealed class DeadValleyReentryTests : IAsyncLifetime
{
    private const int LargeBoss = 1430001, FieldStage = 101003010;

    private TestServer _server = null!;

    private TestClient _first = null!;

    private Zone _valley = null!;

    private bool _populated;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _first = _server.Connect(await _server.CreateCharacterAsync(classId: 1));

        var rules = _server.Get<DeadValleyRulesRegistry>();
        _populated = rules.Info is not null;
        _valley = _server.Get<WorldService>().ZoneFor(rules.StageId);
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private DeadValleyBattleRegistry Battles => _server.Get<DeadValleyBattleRegistry>();

    private async Task<ContentProgress?> StayAsync()
    {
        ContentProgress? stay = null;
        await _first.RunAsync<DungeonService>(async (dungeons, _) =>
            stay = await dungeons.StayAsync(_first.CharacterId, DungeonService.DeadValley));

        return stay;
    }

    /// <summary>The fighter scored a large boss, then its battle (and its stay with it) ran out.</summary>
    private async Task EndBattleAsync()
    {
        await Battles.OnMonsterKilledAsync(Battles.Fighter(_first.CharacterId)!.Player!, LargeBoss);

        var ended = UnixTime.Now - 1;
        Battles.Battles.Single(battle => battle.Find(_first.CharacterId) is not null).EndsAt = ended;

        await _first.RunAsync<ContentProgressService>(async (progress, _) =>
        {
            var stay = (await progress.FindAsync(_first.CharacterId, ContentKinds.DungeonStay, DungeonService.DeadValley))!;
            stay.Time = ended;
            ContentProgressService.Touch(stay);
            await progress.SaveAsync();
        });
    }

    private Task SweepAsync() =>
        _server.Get<DeadValleyBattleEndRegistry>().SweepAsync(UnixTime.Now + DeadValleyBattleEndRegistry.GraceSeconds);

    private async Task<List<_dead_valley_battle_log>> LogAsync()
    {
        List<_dead_valley_battle_log> log = [];
        await _first.RunAsync<DeadValleyService>(async (valley, _) => log = await valley.LogAsync(_first.CharacterId));

        return log;
    }

    [GameDataFact]
    public async Task Entering_again_after_the_battle_ended_finishes_it_and_joins_a_running_battle()
    {
        if (!_populated) return;

        await _first.EnterWorldAsync(_valley.StageId, 100, 200);
        var player = _server.Get<WorldService>().Find(_first.CharacterId)!;
        await DeadValleyEntry.JoinAsync(_server, _first, player, _valley);
        await EndBattleAsync();

        await DeadValleyEntry.JoinAsync(_server, _first, player, _valley);

        Assert.Equal(750, Assert.Single(await LogAsync()).Point);
        Assert.Equal(0, Battles.Fighter(_first.CharacterId)!.Score);
        Assert.True((await StayAsync())!.Time > UnixTime.Now);
        Assert.Single(_first.Received<GAME_CLIENT_DEADVALLEY_BATTLE_RESULT>(PacketType.GameClientDeadvalleyBattleResult));

        await SweepAsync();
        Assert.NotNull(Battles.Fighter(_first.CharacterId));
    }

    [GameDataFact]
    public async Task A_fighter_finished_while_away_gets_its_result_on_its_live_session()
    {
        if (!_populated) return;

        var stale = new PlayerEntity
        {
            Session = new Session(new MemoryStream(), "Test", "test", new PacketCipherKey(new byte[16]), NullLogger.Instance),
            CharacterId = _first.CharacterId,
            ZoneUid = _valley.Uid,
            Name = "Stale",
        };
        await DeadValleyEntry.JoinAsync(_server, _first, stale, _valley);
        await EndBattleAsync();
        await _first.EnterWorldAsync(FieldStage, 0, 0);

        await SweepAsync();

        Assert.Single(_first.Received<GAME_CLIENT_DEADVALLEY_BATTLE_RESULT>(PacketType.GameClientDeadvalleyBattleResult));
    }

    [GameDataFact]
    public async Task A_fighter_finished_while_offline_has_its_stay_ended_and_is_moved_out_of_the_valley()
    {
        if (!_populated) return;

        await DeadValleyEntry.EnterAsync(_server, _first, _valley, 1);
        await EndBattleAsync();
        await _server.Get<WorldService>().LeaveAsync(_server.Get<WorldService>().Find(_first.CharacterId)!, reason: 0);
        await _first.RunAsync<CharacterService>((characters, _) =>
            characters.SaveLocationAsync(_first.CharacterId, 1, 2, 3, _valley.StageId));

        await SweepAsync();

        Assert.Equal(0, (await StayAsync())!.Value);
        await _first.RunAsync<CharacterService>(async (characters, _) =>
            Assert.NotEqual(_valley.StageId, (await characters.FindAsync(_first.CharacterId))!.Location.StageId));
        Assert.Equal(750, Assert.Single(await LogAsync()).Point);
    }
}
