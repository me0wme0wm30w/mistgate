using Microsoft.Extensions.DependencyInjection;
using Mistgate.Config;
using Mistgate.Game.Combat.Kills;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Admin;

/// <summary>The operator drop rates scale monster loot: 0 % drops nothing, 100 % is the table.</summary>
public sealed class GameRatesTests
{
    [GameDataFact]
    public async Task Zero_rates_drop_neither_items_nor_currency()
    {
        await using var server = await TestServer.StartAsync(new ServerConfig { DropRatePercent = 0, MoneyDropRatePercent = 0 });
        await using var scope = server.Services.CreateAsyncScope();
        var drops = scope.ServiceProvider.GetRequiredService<MonsterDropService>();
        var dropIds = TestServer.Data.Table("DROP_ITEM").Rows.Take(50).Select(row => row.Int("DropItemId")).ToList();

        for (var attempt = 0; attempt < 20; attempt++)
        {
            foreach (var dropId in dropIds)
            {
                var (costs, items) = drops.Roll(dropId, classId: 1, monsterLevel: 10);
                Assert.Empty(costs);
                Assert.Empty(items);
            }
        }
    }

    [GameDataFact]
    public async Task Official_rates_drop_from_the_tables()
    {
        await using var server = await TestServer.StartAsync();
        await using var scope = server.Services.CreateAsyncScope();
        var drops = scope.ServiceProvider.GetRequiredService<MonsterDropService>();
        var dropIds = TestServer.Data.Table("DROP_ITEM").Rows.Take(50).Select(row => row.Int("DropItemId")).ToList();

        var anything = Enumerable.Range(0, 20)
            .SelectMany(_ => dropIds)
            .Select(dropId => drops.Roll(dropId, classId: 1, monsterLevel: 10))
            .Any(drop => drop.Costs.Count > 0 || drop.Items.Count > 0);

        Assert.True(anything);
    }
}
