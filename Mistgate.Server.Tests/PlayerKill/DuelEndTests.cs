using Mistgate.Config;
using Mistgate.Game.Duel;
using Mistgate.Game.World;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Duel;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.PlayerKill;

/// <summary>
/// How duels end besides a decisive hit: the time limit (no winner), a side leaving its zone or the game (it loses), a
/// side killed by someone else (no winner), and the cooldown that follows every end.
/// </summary>
public sealed class DuelEndTests : IAsyncLifetime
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

    private DuelRegistry Duels => _server.Get<DuelRegistry>();

    private PlayerEntity Player(TestClient client) => _server.Get<WorldService>().Find(client.CharacterId)!;

    private async Task<long> StartDuelAsync()
    {
        long endsAtMs = 0;
        await _first.RunAsync<DuelService>(async (duels, _) =>
            endsAtMs = (await duels.StartAsync(Player(_first), Player(_second)))?.EndsAtMs ?? 0);

        _first.ClearSent();
        _second.ClearSent();

        return endsAtMs;
    }

    private static GAME_CLIENT_DUEL_END EndOf(TestClient client) =>
        Assert.Single(client.Received<GAME_CLIENT_DUEL_END>(PacketType.GameClientDuelEnd));

    [GameDataFact]
    public async Task A_duel_lasts_the_configured_time_after_its_countdown()
    {
        var before = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var endsAtMs = await StartDuelAsync();
        var length = TimeSpan.FromSeconds(_server.Get<ServerConfig>().DuelSeconds) + _server.Get<DuelRulesRegistry>().StartDelay;

        Assert.Equal(180, _server.Get<ServerConfig>().DuelSeconds);
        Assert.InRange(endsAtMs - before, (long)length.TotalMilliseconds - 1000, (long)length.TotalMilliseconds + 1000);
    }

    [GameDataFact]
    public async Task A_duel_whose_time_is_up_ends_without_a_winner()
    {
        await StartDuelAsync();

        await _server.Get<DuelWatchRegistry>().TickAsync(DateTime.UtcNow.AddSeconds(10));
        Assert.True(Duels.InDuel(_first.CharacterId));

        await _server.Get<DuelWatchRegistry>().TickAsync(DateTime.UtcNow.AddMinutes(4));

        Assert.False(Duels.InDuel(_first.CharacterId));
        Assert.False(Duels.InDuel(_second.CharacterId));

        foreach (var client in new[] { _first, _second })
        {
            var end = EndOf(client);
            Assert.Equal(0, end.WinnerUid);
            Assert.Equal(0, end.LoserUid);
            Assert.NotEmpty(client.Received<GAME_CLIENT_PK_MODE>(PacketType.GameClientPkMode));
        }
    }

    [GameDataFact]
    public async Task A_duelist_who_leaves_its_zone_loses()
    {
        await StartDuelAsync();

        await _server.Get<WorldService>().LeaveAsync(Player(_first), reason: 0);

        Assert.False(Duels.InDuel(_second.CharacterId));
        Assert.Equal(_second.CharacterId, EndOf(_first).WinnerUid);
        Assert.Equal(_first.CharacterId, EndOf(_second).LoserUid);
    }

    [GameDataFact]
    public async Task A_duelist_who_warps_away_loses_and_keeps_the_duel_cooldown()
    {
        await StartDuelAsync();

        await _first.EnterWorldAsync(300330, 0, 0);

        Assert.Equal(_first.CharacterId, EndOf(_second).LoserUid);

        var cooldown = false;
        await _first.RunAsync<DuelService>((duels, _) =>
        {
            cooldown = duels.OnCooldown(_first.CharacterId);
            return Task.CompletedTask;
        });
        Assert.True(cooldown);
    }

    [GameDataFact]
    public async Task A_duelist_killed_by_someone_else_ends_the_duel_without_a_winner()
    {
        await StartDuelAsync();
        var watch = _server.Get<DuelWatchRegistry>();

        // the opponent's kill is the duel's own business (decided by the hit)
        await watch.OnPlayerDiedAsync(Player(_first), _second.CharacterId);
        Assert.True(Duels.InDuel(_first.CharacterId));

        await watch.OnPlayerDiedAsync(Player(_first), killerId: 0);

        Assert.False(Duels.InDuel(_first.CharacterId));
        Assert.Equal(0, EndOf(_second).WinnerUid);
    }

    [GameDataFact]
    public async Task A_duel_end_starts_the_cooldown_before_the_next_request()
    {
        await StartDuelAsync();
        await _first.SendAsync<DuelGiveupHandler>(new CLIENT_GAME_DUEL_GIVEUP());

        Assert.Equal(_second.CharacterId, EndOf(_first).WinnerUid);

        await _first.SendAsync<DuelRequestHandler>(new CLIENT_GAME_DUEL_REQUEST { TargetUid = _second.CharacterId });

        var reply = Assert.Single(_first.Received<GAME_CLIENT_DUEL_REQUEST>(PacketType.GameClientDuelRequest));
        Assert.Equal((int)PacketError.DuelCannotRequestDuelRecentlyUser, reply.Result);
    }
}
