using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Runtime;
using Mistgate.Game.Rewards;
using Mistgate.Game.Runtime;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Runtime;

/// <summary>
/// The snapshot store: every state is saved under its key in the database, a snapshot older than the configured age or
/// of another layout version is ignored at boot, and a fresh one is restored.
/// </summary>
public sealed class RuntimeStateRegistryTests : IAsyncLifetime
{
    private const long ZoneUid = 101003010;

    private TestServer _server = null!;

    private TestServer? _restarted;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _server.Get<ZoneLootRegistry>().AddExp(3, ZoneUid, 500);
    }

    public async Task DisposeAsync()
    {
        if (_restarted is not null)
        {
            await _restarted.DisposeAsync();
        }

        await _server.DisposeAsync();
    }

    private async Task<long> RestoredExpAsync(DateTime bootTime)
    {
        _restarted = await _server.RestartAsync();
        await _restarted.Get<RuntimeStateRegistry>().RestoreAllAsync(bootTime);

        return _restarted.Get<ZoneLootRegistry>().Exp(3, ZoneUid);
    }

    [GameDataFact]
    public async Task Every_state_is_saved_under_its_key()
    {
        var saved = await _server.Get<RuntimeStateRegistry>().SaveAllAsync(DateTime.UtcNow);

        var keys = await _server.WithDbAsync(db => db.Set<RuntimeStateRecord>().Select(record => record.Key).ToListAsync());

        Assert.Equal(_server.Get<IEnumerable<IRuntimeState>>().Count(), saved);
        Assert.Contains("rewards.zone-loot", keys);
        Assert.Contains("bosses.world", keys);
        Assert.Equal(keys.Count, keys.Distinct().Count());
    }

    [GameDataFact]
    public async Task A_fresh_snapshot_is_restored()
    {
        var now = DateTime.UtcNow;
        await _server.Get<RuntimeStateRegistry>().SaveAllAsync(now);

        Assert.Equal(500, await RestoredExpAsync(now.AddMinutes(5)));
    }

    [GameDataFact]
    public async Task A_stale_snapshot_is_discarded()
    {
        var now = DateTime.UtcNow;
        await _server.Get<RuntimeStateRegistry>().SaveAllAsync(now);

        var tooOld = _server.Get<RuntimeStateRegistry>().MaxAge + TimeSpan.FromMinutes(1);

        Assert.Equal(0, await RestoredExpAsync(now + tooOld));
    }

    [GameDataFact]
    public async Task A_snapshot_of_another_layout_version_is_ignored()
    {
        var now = DateTime.UtcNow;
        await _server.Get<RuntimeStateRegistry>().SaveAllAsync(now);
        await _server.WithDbAsync(async db =>
        {
            var record = await db.Set<RuntimeStateRecord>().FindAsync("rewards.zone-loot");
            record!.Version = 99;
            await db.SaveChangesAsync();
        });

        Assert.Equal(0, await RestoredExpAsync(now));
    }

    [GameDataFact]
    public async Task A_later_save_replaces_the_earlier_one()
    {
        var registry = _server.Get<RuntimeStateRegistry>();
        await registry.SaveAllAsync(DateTime.UtcNow);
        _server.Get<ZoneLootRegistry>().AddExp(3, ZoneUid, 250);
        await registry.SaveAllAsync(DateTime.UtcNow);

        Assert.Equal(750, await RestoredExpAsync(DateTime.UtcNow));
    }
}
