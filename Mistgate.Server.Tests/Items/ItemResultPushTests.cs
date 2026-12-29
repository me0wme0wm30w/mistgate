using Mistgate.Domain.Growth;
using Mistgate.Game.Costs;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Item;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Items;

/// <summary>
/// Requests whose result has no reply of its own push every item they change: the upgraded item of a legacy upgrade
/// (CLIENT_GAME_UPGRADE_ITEM, grade 1 weapon 200101000 at level 0: certain success, one 508100001 plus 800 copper and 500 of
/// money 12) and a jewel taken out of its socket go out as an item update, the used material as a stack change.
/// </summary>
public sealed class ItemResultPushTests : IAsyncLifetime
{
    private const int Weapon = 200101000;
    private const int SmeltingStone = 508100001;
    private const int MoneyTwelve = 12;
    private const int Jewel = 801200002;

    private GrowthTestBed _bed = null!;

    public async Task InitializeAsync() => _bed = await GrowthTestBed.StartAsync();

    public async Task DisposeAsync() => await _bed.DisposeAsync();

    private IReadOnlyList<_character_inven_item> UpdatedItems() =>
        _bed.Client.Received<GAME_CLIENT_NOTIFY_STAGE_CLEAR_UPDATE_ITEM>(PacketType.GameClientNotifyStageClearUpdateItem)
            .SelectMany(update => update.UpdateItems)
            .ToList();

    [GameDataFact]
    public async Task A_legacy_upgrade_pushes_the_upgraded_item_and_the_material()
    {
        var weapon = await _bed.SeedItemAsync(Weapon);
        var stone = await _bed.SeedItemAsync(SmeltingStone, count: 3);
        await _bed.SeedCurrencyAsync(MoneyId.Copper, 10_000);
        await _bed.SeedCurrencyAsync(MoneyTwelve, 10_000);
        _bed.Client.ClearSent();

        await _bed.Client.SendAsync<UpgradeItemHandler>(new CLIENT_GAME_UPGRADE_ITEM { UpgradeItemuid = (ulong)weapon });

        var level = (await _bed.ItemAsync(weapon))!.SmeltingLevel;
        Assert.True(level > 0);
        var upgraded = Assert.Single(UpdatedItems());
        Assert.Equal(((ulong)weapon, level), (upgraded.ItemUid, (int)upgraded.SmeltingLevel));
        var stack = Assert.Single(_bed.Client.Received<_packet_s_change_item_stack>(PacketType.GameClientChangeItemStack));
        Assert.Equal(((ulong)stone, 2), (stack.ItemInfo.Itemuid, stack.ItemInfo.Itemcount));
    }

    [GameDataFact]
    public async Task Taking_a_jewel_out_pushes_it_into_the_bag()
    {
        var weapon = await _bed.SeedItemAsync(Weapon);
        await _bed.SeedSlotAsync(BindingKind.Jewel, weapon, 1, Jewel);
        _bed.Client.ClearSent();

        await _bed.Client.SendAsync<ExtractionJewelHandler>(new CLIENT_GAME_EXTRACTION_JEWEL
        {
            ItemUid = (ulong)weapon,
            JewelSlot = 1,
        });

        var jewel = Assert.Single(UpdatedItems());
        Assert.Equal((uint)Jewel, jewel.ItemIndex);
        Assert.Equal(1, await _bed.CountItemAsync(Jewel));
    }
}
