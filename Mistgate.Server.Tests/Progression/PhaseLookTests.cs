using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Characters;
using Mistgate.Game.Items;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.CharacterPhase;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Progression;

/// <summary>
/// Class phases keep a look per class: the customize_list sent when a phase class is unlocked is worn while that class
/// is active, and switching back puts the origin class's look on again.
/// </summary>
public sealed class PhaseLookTests : IAsyncLifetime
{
    private const int Warrior = 1;
    private const int PhaseClass = 2;
    private const int PhaseItem = 1813000002;

    private TestServer _server = null!;

    public async Task InitializeAsync() => _server = await TestServer.StartAsync();

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private Task<List<(int Type, int Value)>> LookAsync(long characterId)
    {
        return _server.WithDbAsync(async db =>
        {
            var character = await db.Characters
                .AsNoTracking()
                .Include(x => x.Customization)
                .SingleAsync(x => x.Id == characterId);

            return character.Customization.Select(part => (part.Type, part.Value)).OrderBy(part => part.Type).ToList();
        });
    }

    private static async Task<int> SwitchAsync(TestClient client, int classId)
    {
        client.ClearSent();
        await client.SendAsync<CharacterPhaseHandler>(new CLIENT_GAME_CHARACTER_PHASE { PhaseClass = classId });

        return Assert.Single(client.Received<GAME_CLIENT_CHARACTER_PHASE>(PacketType.GameClientCharacterPhase)).Result;
    }

    [GameDataFact]
    public async Task Each_class_wears_the_look_chosen_for_it()
    {
        var client = _server.Connect(await _server.CreateCharacterAsync(Warrior));
        await _server.WithDbAsync(async db =>
        {
            var character = await db.Characters.Include(x => x.Customization).SingleAsync(x => x.Id == client.CharacterId);
            character.Customization.Add(new CustomizeEntry { Type = 1, Value = 11 });
            await db.SaveChangesAsync();
        });
        await client.RunAsync<InventoryService>(async (inventory, _) =>
        {
            await inventory.AddItemAsync(client.CharacterId, PhaseItem);
            await inventory.SaveAsync();
        });

        var create = new CLIENT_GAME_CHARACTER_PHASE_CREATE { PhaseClass = PhaseClass, IsUseItem = true };
        create.CustomizeList.Add(new customize_info { Type = 1, Value = 22 });
        create.CustomizeList.Add(new customize_info { Type = 2, Value = 33 });
        await client.SendAsync<CharacterPhaseCreateHandler>(create);
        var created = Assert.Single(client.Received<GAME_CLIENT_CHARACTER_PHASE_CREATE>(PacketType.GameClientCharacterPhaseCreate));
        Assert.Equal(0, created.Result);

        Assert.Equal(0, await SwitchAsync(client, PhaseClass));
        Assert.Equal([(1, 22), (2, 33)], await LookAsync(client.CharacterId));

        Assert.Equal(0, await SwitchAsync(client, Warrior));
        Assert.Equal([(1, 11)], await LookAsync(client.CharacterId));

        Assert.Equal(0, await SwitchAsync(client, PhaseClass));
        Assert.Equal([(1, 22), (2, 33)], await LookAsync(client.CharacterId));
    }
}
