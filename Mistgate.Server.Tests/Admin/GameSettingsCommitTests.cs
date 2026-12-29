using System.Text.Json;
using Mistgate.Config;
using Mistgate.Game.Settings;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Admin;

/// <summary>
/// Two setting changes at once: each commit reads the stored overrides and puts them in force, and a commit that read
/// earlier never puts its older overrides over those of a commit that read later.
/// </summary>
public sealed class GameSettingsCommitTests : IAsyncLifetime
{
    private static readonly TimeSpan HoldLimit = TimeSpan.FromSeconds(2);

    private TestServer _server = null!;

    public async Task InitializeAsync() => _server = await TestServer.StartAsync();

    public async Task DisposeAsync() => await _server.DisposeAsync();

    [GameDataFact]
    public async Task A_slow_commit_does_not_undo_a_change_committed_meanwhile()
    {
        await using var database = await ScratchDatabase.CreateAsync();
        var registry = _server.Get<GameSettingsRegistry>();
        var pause = new ReaderClosePause(IsReadOfEveryOverride, HoldLimit);
        await using var slowDb = database.NewContext(pause);
        await using var fastDb = database.NewContext();

        var slow = Task.Run(() => new GameSettingsService(slowDb, registry).SetAsync("ExpRatePercent", Element(250), "slow"));
        await pause.Reached.WaitAsync(TimeSpan.FromSeconds(10));

        var fast = Task.Run(() => new GameSettingsService(fastDb, registry).SetAsync("PkAggressorSeconds", Element(300), "fast"));
        await Task.WhenAny(fast, Task.Delay(TimeSpan.FromMilliseconds(500)));
        pause.Release();
        await Task.WhenAll(slow, fast);

        var config = _server.Get<ServerConfig>();
        Assert.Equal(250, config.ExpRatePercent);
        Assert.Equal(300, config.PkAggressorSeconds);
    }

    private static bool IsReadOfEveryOverride(string sql) =>
        sql.StartsWith("SELECT") && sql.Contains("setting_overrides") && !sql.Contains("WHERE");

    private static JsonElement Element(int value) => JsonSerializer.SerializeToElement(value);
}
