using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Treasure;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Items;

/// <summary>
/// Opening a found treasure (CLIENT_GAME_TREASURE_OPEN) pushes its reward as an item update, so an item the bag did not
/// hold yet appears at once, with its uid.
/// </summary>
public sealed class TreasureOpenPushTests : IAsyncLifetime
{
    private GrowthTestBed _bed = null!;

    public async Task InitializeAsync() => _bed = await GrowthTestBed.StartAsync();

    public async Task DisposeAsync() => await _bed.DisposeAsync();

    [GameDataFact]
    public async Task A_new_reward_item_is_pushed_as_an_item_update()
    {
        var row = TestServer.Data.Table("GREAT_BUILDING_TREASURE").Rows
            .FirstOrDefault(candidate => candidate.Int("RowId") > 0 && candidate.Int("TreasureRewardItem") > 0);
        if (row is null) return;

        var rewardItem = row.Int("TreasureRewardItem");
        Assert.Equal(0, await _bed.CountItemAsync(rewardItem));
        _bed.Client.ClearSent();

        await _bed.Client.SendAsync<TreasureOpenHandler>(new CLIENT_GAME_TREASURE_OPEN { TreasureId = (uint)row.Int("RowId") });

        var pushed = _bed.Client.Received<GAME_CLIENT_NOTIFY_STAGE_CLEAR_UPDATE_ITEM>(PacketType.GameClientNotifyStageClearUpdateItem)
            .SelectMany(update => update.UpdateItems)
            .Single(item => item.ItemIndex == (uint)rewardItem);
        Assert.NotEqual(0ul, pushed.ItemUid);
        Assert.True(await _bed.CountItemAsync(rewardItem) > 0);
    }
}
