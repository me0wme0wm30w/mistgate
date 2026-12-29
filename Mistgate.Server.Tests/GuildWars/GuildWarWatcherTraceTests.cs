using Mistgate.Game.GuildWars;
using Mistgate.Game.GuildWars.Battlefields;
using Mistgate.Game.World;
using Mistgate.Protocol;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.GuildWars;

/// <summary>
/// Watcher trace updates (GuildWarWatcherRegistry): the commander gets the traced fighter's position every step, and a
/// last update that ends the trace when the fighter dies, leaves the battlefield or the battle is over.
/// </summary>
public sealed class GuildWarWatcherTraceTests : IAsyncLifetime
{
    private const int FieldStage = 101003010;

    private TestServer _server = null!;

    private TestClient _watcher = null!;

    private TestClient _target = null!;

    private GuildWarBattle _battle = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _watcher = _server.Connect(await _server.CreateCharacterAsync());
        _target = _server.Connect(await _server.CreateCharacterAsync());

        await _watcher.EnterWorldAsync(FieldStage, 0, 0);
        await _target.EnterWorldAsync(FieldStage, 1200, 3400);
        Target.Hp = 100;

        var world = _server.Get<WorldService>();
        var registry = _server.Get<GuildWarRegistry>();
        _battle = new GuildWarBattle
        {
            Id = registry.NewBattleId(),
            Kind = GuildWarKind.Siege,
            SiteId = 10101,
            Round = 1,
            StageId = FieldStage,
            Zone = world.ZoneFor(0, FieldStage),
            Phase = GuildWarPhase.Battle,
        };
        registry.Add(_battle);
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private PlayerEntity Target => _server.Get<WorldService>().Find(_target.CharacterId)!;

    private GuildWarWatcherRegistry Traces => _server.Get<GuildWarWatcherRegistry>();

    private async Task<_siege_watcher_trace_user_info> StepAsync()
    {
        _watcher.ClearSent();
        await Traces.TickAsync();

        var updates = _watcher.Received<GAME_CLIENT_NTF_SIEGE_WATCHER_TRACE_USER>(PacketType.GameClientNtfSiegeWatcherTraceUser);

        return Assert.Single(updates).SiegeWatcherTraceUserInfo;
    }

    [GameDataFact]
    public async Task A_traced_fighter_position_is_pushed_while_alive_on_the_battlefield()
    {
        Traces.Track(_watcher.CharacterId, _target.CharacterId, _battle);

        var update = await StepAsync();

        Assert.Equal((ulong)_target.CharacterId, update.UserUid);
        Assert.Equal(GuildWarWatcherRegistry.StatusAlive, update.TraceUserStatus);
        Assert.Equal(1200, update.CurPos.X);
        Assert.Equal(_target.CharacterId, Traces.TargetOf(_watcher.CharacterId));
    }

    [GameDataFact]
    public async Task The_trace_ends_when_the_fighter_dies()
    {
        Traces.Track(_watcher.CharacterId, _target.CharacterId, _battle);
        Target.Hp = 0;

        var update = await StepAsync();

        Assert.Equal(GuildWarWatcherRegistry.StatusDead, update.TraceUserStatus);
        Assert.Null(Traces.TargetOf(_watcher.CharacterId));
    }

    [GameDataFact]
    public async Task The_trace_ends_when_the_battle_is_over()
    {
        Traces.Track(_watcher.CharacterId, _target.CharacterId, _battle);
        _battle.Phase = GuildWarPhase.Ended;

        var update = await StepAsync();

        Assert.Equal(GuildWarWatcherRegistry.StatusGone, update.TraceUserStatus);
        Assert.Null(Traces.TargetOf(_watcher.CharacterId));
    }

    [GameDataFact]
    public async Task Switching_target_while_the_old_trace_ends_keeps_the_new_trace()
    {
        var watcher = _server.Get<WorldService>().Find(_watcher.CharacterId)!;
        watcher.Hp = 100;
        Target.Hp = 0;

        for (var i = 0; i < 2000; i++)
        {
            Traces.Track(_watcher.CharacterId, _target.CharacterId, _battle);

            var spins = i % 400;
            var switchTarget = Task.Run(() =>
            {
                Thread.SpinWait(spins);
                Traces.Track(_watcher.CharacterId, _watcher.CharacterId, _battle);
            });

            await Traces.TickAsync();
            await switchTarget;

            Assert.Equal(_watcher.CharacterId, Traces.TargetOf(_watcher.CharacterId));
            Traces.Stop(_watcher.CharacterId);
        }
    }

    [GameDataFact]
    public async Task A_stopped_trace_sends_nothing()
    {
        Traces.Track(_watcher.CharacterId, _target.CharacterId, _battle);
        Traces.Stop(_watcher.CharacterId);

        _watcher.ClearSent();
        await Traces.TickAsync();

        Assert.Empty(_watcher.Received<GAME_CLIENT_NTF_SIEGE_WATCHER_TRACE_USER>(PacketType.GameClientNtfSiegeWatcherTraceUser));
    }
}
