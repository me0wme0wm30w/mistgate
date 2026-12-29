using Mistgate.Game.DeadValley;
using Mistgate.Game.Stats;
using Mistgate.Game.World;
using Mistgate.Protocol;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Stats;

/// <summary>
/// The dragon rage gauge recovers on its own every vitals tick by the class's MaxRagePerRecovery share of MaxRage (plus
/// the rage stats), and uses the class's DEAD_VALLEY_CHARACTER values inside Dead Valley.
/// </summary>
public sealed class RageRegenTests : IAsyncLifetime
{
    private const int FieldStage = 101003010;
    private const int Warrior = 1;

    private TestServer _server = null!;
    private TestClient _client = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _client = _server.Connect(await _server.CreateCharacterAsync(Warrior, level: 50));
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private static CharacterStats Stats(params (int Id, long Value)[] values) =>
        new(Warrior, 50, values.ToDictionary(value => value.Id, value => value.Value), 0);

    private RageRulesRegistry Rules => _server.Get<RageRulesRegistry>();

    [GameDataFact]
    public void The_class_table_gives_the_gauge_and_its_recovery()
    {
        var row = TestServer.Data.Table("CLASS").Find("ClassId", Warrior)!;
        var rule = Rules.For(Warrior, FieldStage);

        Assert.Equal(row.Int("MaxRage"), rule.MaxRage);
        Assert.Equal(row.Int("MaxRagePerRecovery"), rule.RecoveryRatio);
        Assert.Equal(row.Int("MaxRage") * row.Int("MaxRagePerRecovery") / 10000, rule.PerTick);
        Assert.True(rule.PerTick > 0);
    }

    [GameDataFact]
    public void Rage_stats_add_to_the_class_values()
    {
        var plain = Rules.For(Warrior, FieldStage);
        var slowed = Rules.For(Warrior, FieldStage, Stats((StatusId.RatioMaxRagePerRecovery, -75), (StatusId.AddMaxRage, 100)));

        Assert.Equal(plain.MaxRage + 100, slowed.MaxRage);
        Assert.Equal(plain.RecoveryRatio - 75, slowed.RecoveryRatio);
    }

    [GameDataFact]
    public void Dead_valley_uses_its_own_class_values()
    {
        var valley = _server.Get<DeadValleyRulesRegistry>();
        if (valley.Info is null)
        {
            return;
        }

        var row = valley.CharacterRow(Warrior);
        Assert.NotNull(row);

        var rule = Rules.For(Warrior, valley.StageId);
        Assert.Equal(row.Int("MaxRage"), rule.MaxRage);
        Assert.Equal(row.Int("MaxRagePerRecovery"), rule.RecoveryRatio);
    }

    [GameDataFact]
    public async Task A_living_player_recovers_rage_every_tick_and_is_told()
    {
        await _client.EnterWorldAsync(FieldStage, 0, 0);
        var player = _server.Get<WorldService>().Find(_client.CharacterId)!;
        player.Hp = player.MaxHp = 1000;

        var vitals = _server.Get<VitalsRegenRegistry>();
        vitals.Update(_client.CharacterId, Stats((StatusId.MaxHp, 1000)), 0, 0, rage: 0, stageId: FieldStage);
        _client.ClearSent();

        await vitals.TickAsync();

        var perTick = Rules.For(Warrior, FieldStage).PerTick;
        Assert.Equal(perTick, vitals.Find(_client.CharacterId)!.Rage);

        var change = _client.Received<_packet_s_change_info>(PacketType.GameClientChangeInfo).Last();
        Assert.Equal((uint)perTick, change.Rage);
    }

    [GameDataFact]
    public async Task Entering_and_leaving_dead_valley_switches_the_rage_rule()
    {
        var valley = _server.Get<DeadValleyRulesRegistry>();
        if (valley.Info is null)
        {
            return;
        }

        await _client.EnterWorldAsync(FieldStage, 0, 0);
        var player = _server.Get<WorldService>().Find(_client.CharacterId)!;
        player.Hp = player.MaxHp = 1000;

        var vitals = _server.Get<VitalsRegenRegistry>();
        vitals.Update(_client.CharacterId, Stats((StatusId.MaxHp, 1000)), 0, 0, rage: 0, stageId: FieldStage);
        var entry = vitals.Find(_client.CharacterId)!;

        player.StageId = valley.StageId;
        await vitals.TickAsync();
        Assert.Equal(valley.StageId, entry.RageStageId);
        Assert.Equal(valley.CharacterRow(Warrior)!.Int("MaxRage"), entry.MaxRage);

        player.StageId = FieldStage;
        await vitals.TickAsync();
        Assert.Equal(FieldStage, entry.RageStageId);
        Assert.Equal(Rules.For(Warrior, FieldStage).MaxRage, entry.MaxRage);
    }
}
