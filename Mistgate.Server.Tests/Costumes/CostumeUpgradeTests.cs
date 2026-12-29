using Mistgate.Domain.Costumes;
using Mistgate.Game.Costumes;
using Mistgate.Game.Items;
using Mistgate.Protocol;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Costumes;

/// <summary>
/// Legacy costume upgrade (60043, COSTUME_ITEM). The current game data has no such feature: the COSTUME_ITEM materials
/// (110xxxxxx) are no ITEM rows, so a step that needs them is refused and nothing is charged. Costume 101001 = class 1,
/// part 1 (WEAPON): COSTUME_ITEM 10101 needs nothing, 10102 needs six dead material ids.
/// </summary>
public sealed class CostumeUpgradeTests : IAsyncLifetime
{
    private const int Costume = 101001;

    private TestServer _server = null!;
    private long _characterId;
    private TestClient _client = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _characterId = await _server.CreateCharacterAsync();
        _client = _server.Connect(_characterId);

        await _server.WithDbAsync(db =>
        {
            db.Set<CharacterCostume>().Add(new CharacterCostume { CharacterId = _characterId, CostumeId = Costume });
            return db.SaveChangesAsync();
        });
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private async Task<int> UpgradeAsync()
    {
        var result = -1;
        await _client.RunAsync<CostumeService>(async (costumes, _) =>
        {
            result = await costumes.UpgradeAsync(_characterId, Costume, new ItemChanges());
            await costumes.SaveAsync();
        });

        return result;
    }

    private Task<int> LevelAsync()
    {
        return _server.WithDbAsync(async db =>
        {
            var costume = await db.Set<CharacterCostume>().FindAsync(_characterId, Costume);

            return costume?.UpgradeLevel ?? -1;
        });
    }

    [GameDataFact]
    public async Task A_step_whose_materials_are_not_items_is_refused_and_nothing_changes()
    {
        // Step 1 needs no materials.
        Assert.Equal(ItemOpsService.Ok, await UpgradeAsync());
        Assert.Equal(1, await LevelAsync());

        // Step 2 needs the dead 110xxxxxx ids.
        Assert.Equal((int)PacketError.CostumeNotComplateCondition, await UpgradeAsync());
        Assert.Equal(1, await LevelAsync());
    }

    [GameDataFact]
    public async Task Steps_outside_1_to_3_have_no_row()
    {
        var costumeRow = TestServer.Data.Table("COSTUME").Find("CostumeId", Costume)!;
        var found = new List<int?>();

        await _client.RunAsync<CostumeService>((costumes, _) =>
        {
            var steps = new[] { 0, 1, 3, 4 };
            found.AddRange(steps.Select(step => costumes.UpgradeStep(costumeRow, step)?.Int("CostumeItemId")));
            return Task.CompletedTask;
        });

        Assert.Equal(new int?[] { null, 10101, 10103, null }, found);
    }
}
