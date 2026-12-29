using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;
using Mistgate.Game.Runtime;
using Mistgate.Game.Stats;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Runtime;

/// <summary>A running exp booster's pool is written out by the checkpoint, not only when spending stops.</summary>
public sealed class ExpBoosterCheckpointTests : IAsyncLifetime
{
    private TestServer _server = null!;

    private TestClient _client = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _client = _server.Connect(await _server.CreateCharacterAsync());
        await _client.EnterWorldAsync(101003010, 0, 0);
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private async Task<long> StoredSecondsAsync()
    {
        long seconds = 0;
        await _client.RunAsync<GrowthService>(async (growth, _) =>
            seconds = (await growth.FindAsync(_client.CharacterId, GrowthKind.ExpBooster, 0))?.Exp ?? 0);

        return seconds;
    }

    [GameDataFact]
    public async Task The_checkpoint_writes_the_seconds_spent_so_far()
    {
        var booster = _server.Get<ExpBoosterRegistry>();
        await booster.ChargeAsync(_client.CharacterId, 3600, fromItem: true);
        await booster.OnKillAsync(_client.CharacterId, 100);

        _server.Clock.Advance(TimeSpan.FromSeconds(2.2));
        Assert.Equal(3600, await StoredSecondsAsync());

        await _server.Get<RuntimeStateRegistry>().SaveAllAsync(DateTime.UtcNow);

        // The two whole seconds spent so far.
        Assert.Equal(3598, await StoredSecondsAsync());
    }
}
