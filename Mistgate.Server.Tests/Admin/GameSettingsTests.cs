using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Mistgate.Config;
using Mistgate.Game.Combat;
using Mistgate.Game.ContentLocks;
using Mistgate.Game.Settings;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Admin;

/// <summary>
/// Run-time settings: an operator value overrides the file value, applies at once when live, waits for the next start
/// when restart-only, survives restarts, is validated, can be reset, and every change is in the history.
/// </summary>
public sealed class GameSettingsTests : IAsyncLifetime
{
    private TestServer _server = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync(new ServerConfig { PkAggressorSeconds = 90 });
        await InScopeAsync(services => services.GetRequiredService<GameSettingsService>().LoadAsync());
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private ServerConfig Config => _server.Get<ServerConfig>();

    [GameDataFact]
    public async Task A_live_setting_applies_at_once_and_survives_a_restart()
    {
        var change = await SetAsync("ExpRatePercent", 250);

        Assert.True(change.Succeeded);
        Assert.Equal(250, Config.ExpRatePercent);
        Assert.False(change.After!.RestartPending);

        await using var restarted = await _server.RestartAsync();
        restarted.Get<ServerConfig>().ExpRatePercent = 100;
        await using (var scope = restarted.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<GameSettingsService>().LoadAsync();
        }

        Assert.Equal(250, restarted.Get<ServerConfig>().ExpRatePercent);
    }

    [GameDataFact]
    public async Task The_state_shows_official_default_file_value_override_and_effective_value()
    {
        await SetAsync("PkAggressorSeconds", 120);

        var state = _server.Get<GameSettingsRegistry>().State("pkaggressorseconds")!;

        Assert.Equal(60, state.Default.GetInt32());
        Assert.Equal(90, state.File.GetInt32());
        Assert.Equal(120, state.Override!.Value.GetInt32());
        Assert.Equal(120, state.Effective.GetInt32());
    }

    [GameDataTheory]
    [InlineData("PkAggressorSeconds", "0")]
    [InlineData("PkAggressorSeconds", "\"ten\"")]
    [InlineData("PkAggressorSeconds", "1.5")]
    [InlineData("BuffAlignRounding", "\"Sideways\"")]
    [InlineData("GuildWarSealedSites", "[\"Tournament:1\"]")]
    [InlineData("ConquerRounds", "[\"25:00-26:00\"]")]
    [InlineData("SiegeCaptureLocation", "\"somewhere\"")]
    [InlineData("ContentLocks", "[\"locked\"]")]
    public async Task Invalid_values_are_refused_and_change_nothing(string key, string json)
    {
        var before = Config.PkAggressorSeconds;

        var change = await SetAsync(key, JsonDocument.Parse(json).RootElement);

        Assert.False(change.Succeeded);
        Assert.NotNull(change.Error);
        Assert.Equal(before, Config.PkAggressorSeconds);
        Assert.Null(_server.Get<GameSettingsRegistry>().State(key)!.Override);
    }

    [GameDataFact]
    public async Task An_unknown_or_infrastructure_key_is_not_a_setting()
    {
        var change = await SetAsync("HttpPort", 9999);

        Assert.True(change.UnknownKey);
        Assert.Equal(8080, Config.HttpPort);
    }

    [GameDataFact]
    public async Task A_restart_setting_is_stored_but_waits_for_the_next_start()
    {
        var change = await SetAsync("SiegeReadyMinutes", 20);

        Assert.True(change.Succeeded);
        Assert.Equal(10, Config.SiegeReadyMinutes);
        Assert.True(change.After!.RestartPending);

        await using var restarted = await _server.RestartAsync();
        restarted.Get<ServerConfig>().SiegeReadyMinutes = 10;
        await using (var scope = restarted.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<GameSettingsService>().LoadAsync();
        }

        Assert.Equal(20, restarted.Get<ServerConfig>().SiegeReadyMinutes);
        Assert.False(restarted.Get<GameSettingsRegistry>().State("SiegeReadyMinutes")!.RestartPending);
    }

    [GameDataFact]
    public async Task A_reset_puts_the_file_value_back()
    {
        await SetAsync("PkAggressorSeconds", 300);

        var reset = await InScopeAsync(services =>
            services.GetRequiredService<GameSettingsService>().ResetAsync("PkAggressorSeconds"));

        Assert.True(reset.Succeeded);
        Assert.Equal(90, Config.PkAggressorSeconds);
        Assert.Null(reset.After!.Override);
    }

    [GameDataFact]
    public async Task Cached_game_rules_pick_up_a_live_change()
    {
        Assert.Empty(_server.Get<ContentLockRegistry>().Locks);
        var floorBefore = _server.Get<CombatConstantsRegistry>().Current.MonsterKillFloor;

        await SetAsync("ContentLocks", JsonDocument.Parse("[\"12:3\"]").RootElement);
        await SetAsync("Developer.MonsterDamageFloor", true);

        var locked = Assert.Single(_server.Get<ContentLockRegistry>().Locks);
        Assert.Equal(12, locked.ContentsType);
        Assert.Equal(3, locked.ContentsValue);
        Assert.False(floorBefore);
        Assert.True(_server.Get<CombatConstantsRegistry>().Current.MonsterKillFloor);
    }

    [GameDataFact]
    public void Every_catalog_entry_maps_to_a_server_setting_and_a_valid_default()
    {
        var states = _server.Get<GameSettingsRegistry>().States();

        Assert.Equal(GameSettingCatalog.All.Count, states.Count);
        Assert.All(states, state => Assert.Null(GameSettingValidator.Check(state.Definition, state.Default).Error));
        Assert.Equal(states.Count, states.Select(state => state.Definition.Key).Distinct().Count());
    }

    private Task<GameSettingChange> SetAsync<T>(string key, T value) => SetAsync(key, Element(value));

    private Task<GameSettingChange> SetAsync(string key, JsonElement value) =>
        InScopeAsync(services => services.GetRequiredService<GameSettingsService>().SetAsync(key, value, "test"));

    private static JsonElement Element<T>(T value) => JsonSerializer.SerializeToElement(value);

    private async Task<T> InScopeAsync<T>(Func<IServiceProvider, Task<T>> work)
    {
        await using var scope = _server.Services.CreateAsyncScope();

        return await work(scope.ServiceProvider);
    }

    private async Task InScopeAsync(Func<IServiceProvider, Task> work)
    {
        await using var scope = _server.Services.CreateAsyncScope();
        await work(scope.ServiceProvider);
    }
}
