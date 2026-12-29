using Mistgate.Game.Duel;
using Mistgate.Game.Objects;
using Mistgate.Game.PlayerKill;
using Mistgate.Game.World;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Duel;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.PlayerKill;

/// <summary>
/// The duel ground rules of SYSTEM_DATA: the request range, the flag planted between the duelists, the start countdown
/// before blows count, and the ring whose leaving starts a ring-out countdown that loses the duel when it runs out.
/// </summary>
public sealed class DuelRingTests : IAsyncLifetime
{
    private const int FieldStage = 101003010;

    private TestServer _server = null!;
    private TestClient _first = null!;
    private TestClient _second = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _first = _server.Connect(await _server.CreateCharacterAsync(level: 50));
        _second = _server.Connect(await _server.CreateCharacterAsync(level: 50));

        await _first.EnterWorldAsync(FieldStage, 0, 0);
        await _second.EnterWorldAsync(FieldStage, 100, 0);
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private DuelRulesRegistry Rules => _server.Get<DuelRulesRegistry>();

    private PlayerEntity Player(TestClient client) => _server.Get<WorldService>().Find(client.CharacterId)!;

    private async Task<RunningDuel> StartDuelAsync()
    {
        await _first.RunAsync<DuelService>((duels, _) => duels.StartAsync(Player(_first), Player(_second)));

        _first.ClearSent();
        _second.ClearSent();

        return _server.Get<DuelRegistry>().Find(_first.CharacterId)!;
    }

    [GameDataFact]
    public async Task A_duel_cannot_be_requested_from_too_far()
    {
        Player(_second).Position = new _vector3 { X = Rules.RequestDistance + 500 };

        await _first.SendAsync<DuelRequestHandler>(new CLIENT_GAME_DUEL_REQUEST { TargetUid = _second.CharacterId });

        var reply = Assert.Single(_first.Received<GAME_CLIENT_DUEL_REQUEST>(PacketType.GameClientDuelRequest));
        Assert.Equal((int)PacketError.DuelTargetIsFar, reply.Result);
    }

    [GameDataFact]
    public async Task The_flag_stands_between_the_duelists_until_the_duel_ends()
    {
        var duel = await StartDuelAsync();
        var zone = _server.Get<WorldService>().ZoneOf(Player(_first))!;

        var flag = Assert.IsType<WorldObject>(duel.Flag);
        Assert.Equal(Rules.FlagObjectId, flag.Def.ObjectId);
        Assert.Equal((ulong)duel.FlagUid, flag.Uid);
        Assert.Equal(50, flag.Position.X);
        Assert.Contains(zone.Objects.Values, entity => ReferenceEquals(entity, flag));

        await _first.RunAsync<DuelService>((duels, _) => duels.DrawAsync(_first.CharacterId));

        Assert.False(flag.IsVisible);
    }

    [GameDataFact]
    public async Task Nobody_can_use_the_duel_flag()
    {
        var duel = await StartDuelAsync();
        var request = new _packet_c_start_casting { CastingTargetUid = (ulong)duel.FlagUid };

        await _first.RunAsync<GatherService>((gather, ctx) => gather.TryStartAsync(ctx, Player(_first), request));

        var fail = Assert.Single(_first.Received<_packet_s_casting_fail>(PacketType.GameClientCastingFail));
        Assert.Equal((int)PacketError.CastingDeactivateObject, fail.FailReason);
        Assert.True(duel.Flag!.IsVisible);
    }

    [GameDataFact]
    public async Task Blows_count_only_after_the_start_countdown()
    {
        var duel = await StartDuelAsync();
        var zone = _server.Get<WorldService>().ZoneOf(Player(_first))!;
        var arena = _server.Get<PvpArenaRegistry>();

        Assert.Equal(TimeSpan.FromSeconds(5), Rules.StartDelay);
        Assert.True(duel.StartsAt > DateTime.UtcNow);
        Assert.Equal(PvpHitKind.Denied, arena.Decide(zone, Player(_first), Player(_second), 0, 0));
        Assert.True(duel.Fighting(duel.StartsAt));
    }

    [GameDataFact]
    public async Task Staying_out_of_the_ring_loses_the_duel()
    {
        var duel = await StartDuelAsync();
        var watch = _server.Get<DuelWatchRegistry>();
        var outAt = duel.StartsAt.AddSeconds(1);

        Player(_first).Position = new _vector3 { X = Rules.RingRadius + 1000 };
        await watch.TickAsync(outAt);

        var start = Assert.Single(_second.Received<GAME_CLIENT_DUEL_RINGOUT_TIME_START>(
            PacketType.GameClientDuelRingoutTimeStart));
        Assert.Equal(_first.CharacterId, start.UserUid);
        Assert.True(_server.Get<DuelRegistry>().InDuel(_first.CharacterId));

        await watch.TickAsync(outAt + Rules.RingOutTime);

        var end = Assert.Single(_second.Received<GAME_CLIENT_DUEL_END>(PacketType.GameClientDuelEnd));
        Assert.Equal(_second.CharacterId, end.WinnerUid);
        Assert.Equal(_first.CharacterId, end.LoserUid);
    }

    [GameDataFact]
    public async Task Coming_back_into_the_ring_stops_the_ring_out_countdown()
    {
        var duel = await StartDuelAsync();
        var watch = _server.Get<DuelWatchRegistry>();
        var outAt = duel.StartsAt.AddSeconds(1);

        Player(_first).Position = new _vector3 { X = Rules.RingRadius + 1000 };
        await watch.TickAsync(outAt);

        Player(_first).Position = new _vector3 { X = 0 };
        await watch.TickAsync(outAt.AddSeconds(1));
        await watch.TickAsync(outAt + Rules.RingOutTime + TimeSpan.FromSeconds(1));

        var back = Assert.Single(_first.Received<GAME_CLIENT_DUEL_RINGOUT_TIME_END>(PacketType.GameClientDuelRingoutTimeEnd));
        Assert.Equal(_first.CharacterId, back.UserUid);
        Assert.True(_server.Get<DuelRegistry>().InDuel(_first.CharacterId));
    }
}
