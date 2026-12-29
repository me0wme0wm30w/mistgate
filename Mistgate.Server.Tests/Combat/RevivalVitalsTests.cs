using Mistgate.Game.Combat;
using Mistgate.Game.Stats;
using Mistgate.Game.World;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.User;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Combat;

/// <summary>
/// Coming back to life sends the full bars (CHANGE_INFO) at the maxima the character's stats give, after the revival
/// packets: on a revival of one's own and when another player revives it.
/// </summary>
public sealed class RevivalVitalsTests : IAsyncLifetime
{
    private const int Warrior = 1;
    private const int FieldStage = 101003010;

    private TestServer _server = null!;
    private TestClient _client = null!;
    private TestClient _helper = null!;
    private CharacterStats _stats = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _client = _server.Connect(await _server.CreateCharacterAsync(Warrior, level: 10));
        _helper = _server.Connect(await _server.CreateCharacterAsync(Warrior, level: 10));
        await _client.EnterWorldAsync(FieldStage, 0, 0, level: 10);
        await _helper.EnterWorldAsync(FieldStage, 100, 0, level: 10);
        await _client.RunAsync<CharacterStatsService>(async (stats, _) =>
            _stats = (await stats.RefreshAsync(_client.CharacterId, fillVitals: true))!);

        Player.SetHp(0);
        _server.Get<VitalsRegenRegistry>().AddMana(_client.CharacterId, -1_000_000);
        _client.ClearSent();
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private PlayerEntity Player => _server.Get<WorldService>().Find(_client.CharacterId)!;

    private _packet_s_change_info? OwnInfo() =>
        _client.Received<_packet_s_change_info>(PacketType.GameClientChangeInfo)
            .LastOrDefault(info => info.Type == EntityTypes.User && info.Uid == (ulong)_client.CharacterId);

    [GameDataFact]
    public async Task Reviving_sends_the_full_bars_at_the_stat_maxima()
    {
        await _client.SendAsync<RevivalHandler>(new _packet_c_revival { Type = PlayerRevivalService.ReviveInPlace });

        var info = OwnInfo();
        Assert.NotNull(info);
        Assert.Equal(((uint)_stats.MaxHp, (uint)_stats.MaxHp), (info.MaxHp, info.Hp));
        Assert.Equal(((uint)_stats.MaxMana, (uint)_stats.MaxMana), (info.MaxMana, info.Mana));
        Assert.Equal(_stats.MaxHp, Player.Hp);
    }

    [GameDataFact]
    public async Task Being_revived_by_another_player_sends_the_bars()
    {
        await _helper.SendAsync<OneUserRebirthHandler>(new CLIENT_GAME_ONE_USER_REBIRTH { TargetUid = (ulong)_client.CharacterId });

        Assert.Equal(0, _helper.Received<GAME_CLIENT_ONE_USER_REBIRTH>(PacketType.GameClientOneUserRebirth).Single().Result);
        var info = OwnInfo();
        Assert.NotNull(info);
        Assert.Equal(((uint)_stats.MaxHp, (uint)_stats.MaxHp), (info.MaxHp, info.Hp));
    }
}
