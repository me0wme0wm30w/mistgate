using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Item;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Items;

/// <summary>
/// CLIENT_GAME_TRANSFER_ITEM moves a material item's enhancement onto a target of the same kind, grade and tier (and
/// trance group) and uses up the material; anything else is refused and changes nothing.
/// </summary>
public sealed class TransferItemTests : IAsyncLifetime
{
    private const int MagicStone = 801200004;
    private const int SpiritTreasure = 1702200063;

    private GrowthTestBed _bed = null!;

    public async Task InitializeAsync()
    {
        _bed = await GrowthTestBed.StartAsync();
    }

    public async Task DisposeAsync() => await _bed.DisposeAsync();

    private async Task<GAME_CLIENT_TRANSFER_ITEM> TransferAsync(long target, long material)
    {
        var request = new CLIENT_GAME_TRANSFER_ITEM { TargetItemUid = (ulong)target, MaterialItemUid = (ulong)material };

        _bed.Client.ClearSent();
        await _bed.Client.SendAsync<TransferItemHandler>(request);

        return Assert.Single(_bed.Client.Received<GAME_CLIENT_TRANSFER_ITEM>(PacketType.GameClientTransferItem));
    }

    [GameDataFact]
    public async Task A_step_moves_between_two_items_of_the_same_kind()
    {
        var target = await _bed.SeedItemAsync(MagicStone);
        var material = await _bed.SeedItemAsync(MagicStone, tranceStep: 5);

        var reply = await TransferAsync(target, material);

        Assert.Equal(0u, reply.Result);
        Assert.Equal((ulong)material, reply.DelMaterialItemUid);
        Assert.Equal(5, (await _bed.ItemAsync(target))!.TranceStep);
        Assert.Null(await _bed.ItemAsync(material));
    }

    [GameDataFact]
    public async Task A_magic_stone_cannot_give_its_step_to_a_spirit_treasure()
    {
        var target = await _bed.SeedItemAsync(SpiritTreasure);
        var material = await _bed.SeedItemAsync(MagicStone, tranceStep: 7);

        var reply = await TransferAsync(target, material);

        Assert.Equal((uint)PacketError.ItemDiffMaintype, reply.Result);
        Assert.Equal(0, (await _bed.ItemAsync(target))!.TranceStep);
        Assert.NotNull(await _bed.ItemAsync(material));
    }

    [GameDataFact]
    public async Task A_locked_material_is_refused()
    {
        var target = await _bed.SeedItemAsync(MagicStone);
        var material = await _bed.SeedItemAsync(MagicStone, tranceStep: 5, locked: true);

        var reply = await TransferAsync(target, material);

        Assert.Equal((uint)PacketError.ItemLockItem, reply.Result);
        Assert.Equal(0, (await _bed.ItemAsync(target))!.TranceStep);
        Assert.NotNull(await _bed.ItemAsync(material));
    }
}
