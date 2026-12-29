using Mistgate.Game.Characters;
using Mistgate.Game.Combat;
using Mistgate.Game.Stats;
using Mistgate.Game.World;
using Mistgate.Protocol;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Stats;

/// <summary>
/// A stat push that moves the maxima also sends the HP / mana bars (CHANGE_INFO): CHANGE_STAT alone leaves them on the old
/// values. A level-up refills both and sends them. The background buff refresh pushes without a request context.
/// </summary>
public sealed class StatPushVitalsTests : IAsyncLifetime
{
    private const int Warrior = 1;
    private const int FieldStage = 101003010;

    private TestServer _server = null!;
    private TestClient _client = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _client = _server.Connect(await _server.CreateCharacterAsync(Warrior, level: 10));
        await _client.EnterWorldAsync(FieldStage, 0, 0, level: 10);
        await _client.RunAsync<CharacterStatsService>((stats, _) => stats.RefreshAsync(_client.CharacterId, fillVitals: true));
        _client.ClearSent();
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private PlayerEntity Player => _server.Get<WorldService>().Find(_client.CharacterId)!;

    private _packet_s_change_info? OwnInfo() =>
        _client.Received<_packet_s_change_info>(PacketType.GameClientChangeInfo)
            .LastOrDefault(info => info.Type == EntityTypes.User && info.Uid == (ulong)_client.CharacterId);

    [GameDataFact]
    public async Task A_stat_push_that_moves_the_max_hp_sends_the_new_bars()
    {
        var maxHp = Player.MaxHp;
        Player.MaxHp = maxHp + 500;

        await _client.RunAsync<CharacterStatsService>((stats, ctx) => stats.PushAsync(ctx, _client.CharacterId));

        var info = OwnInfo();
        Assert.NotNull(info);
        Assert.Equal((uint)maxHp, info.MaxHp);
        Assert.Equal((uint)Player.Hp, info.Hp);
    }

    [GameDataFact]
    public async Task A_stat_push_that_keeps_the_maxima_sends_no_bars()
    {
        await _client.RunAsync<CharacterStatsService>((stats, ctx) => stats.PushAsync(ctx, _client.CharacterId));

        Assert.Null(OwnInfo());
        Assert.Single(_client.Received<GAME_CLIENT_CHANGE_STAT>(PacketType.GameClientChangeStat));
    }

    [GameDataFact]
    public async Task A_background_stat_push_without_a_request_still_sends_the_stats()
    {
        CharacterStats? pushed = null;

        await _client.RunAsync<CharacterStatsService>(async (stats, _) => pushed = await stats.PushAsync(null, _client.CharacterId));

        Assert.NotNull(pushed);
        Assert.Single(_client.Received<GAME_CLIENT_CHANGE_STAT>(PacketType.GameClientChangeStat));
    }

    [GameDataFact]
    public async Task A_level_up_sends_the_refilled_mana_and_the_new_maxima()
    {
        var vitals = _server.Get<VitalsRegenRegistry>();
        vitals.AddMana(_client.CharacterId, -1_000_000);
        var maxManaBefore = vitals.Find(_client.CharacterId)!.MaxMana;
        var character = await _server.CharacterAsync(_client.CharacterId);

        await _client.RunAsync<ProgressionService>((progression, ctx) =>
            progression.AddExpAsync(ctx, _client.CharacterId, progression.RequiredExp(Warrior, 10) - character.Exp));

        var entry = vitals.Find(_client.CharacterId)!;
        Assert.True(entry.MaxMana > maxManaBefore);
        var info = OwnInfo();
        Assert.NotNull(info);
        Assert.Equal((uint)entry.MaxMana, info.MaxMana);
        Assert.Equal(info.MaxMana, info.Mana);
        Assert.Equal((uint)Player.MaxHp, info.MaxHp);
    }
}
