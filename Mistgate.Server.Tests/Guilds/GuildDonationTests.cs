using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Items;
using Mistgate.Game.Growth;
using Mistgate.GameData;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Guild;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Guilds;

/// <summary>Item donations (GUILD_DONATION DonationType 2) through the handler: only unlocked stacks pay.</summary>
public sealed class GuildDonationTests : IAsyncLifetime
{
    /// <summary>GUILD_DONATION row 3: 10 x item 90202001, rewards the member with cost type 15.</summary>
    private const int DonatedItem = 90202001;

    private const int MemberRewardCost = 15;

    private TestServer _server = null!;
    private long _characterId;
    private TestClient _client = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        (_characterId, _) = await GuildFixtures.MemberAsync(_server);
        _client = _server.Connect(_characterId);
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private static bool TablesLoaded() =>
        TestServer.Data.Table("GUILD_DONATION").Find("DonationId", DonatedItem) is not null;

    private Task SeedAsync(int count, bool locked)
    {
        return _server.WithDbAsync(db =>
        {
            db.Items.Add(new InventoryItem
            {
                CharacterId = _characterId,
                ItemIndex = DonatedItem,
                StackCount = count,
                IsLocked = locked,
            });

            return db.SaveChangesAsync();
        });
    }

    private Task<int> CountAsync()
    {
        return _server.WithDbAsync(db => db.Items
            .Where(item => item.CharacterId == _characterId && item.ItemIndex == DonatedItem)
            .SumAsync(item => item.StackCount));
    }

    private Task<long> RewardAsync()
    {
        return _server.WithDbAsync(db => db.Currencies
            .Where(currency => currency.CharacterId == _characterId && currency.CostSubType == MemberRewardCost)
            .Select(currency => currency.Amount)
            .SingleOrDefaultAsync());
    }

    private async Task<int> DonateAsync()
    {
        _client.ClearSent();
        await _client.SendAsync<GuildDonationHandler>(new CLIENT_GAME_GUILD_DONATION { CostType = DonatedItem, CostValue = 10 });

        return _client.Received<GAME_CLIENT_GUILD_DONATION>(PacketType.GameClientGuildDonation).Single().Result;
    }

    [GameDataFact]
    public async Task A_locked_stack_does_not_pay_a_donation()
    {
        if (!TablesLoaded()) return;

        await SeedAsync(10, locked: true);

        Assert.Equal((int)PacketError.GuildDonationNotEnoughMeterial, await DonateAsync());
        Assert.Equal(10, await CountAsync());
        Assert.Equal(0, await RewardAsync());
    }

    [GameDataFact]
    public async Task Locked_stacks_do_not_make_up_a_short_unlocked_stack()
    {
        if (!TablesLoaded()) return;

        await SeedAsync(5, locked: false);
        await SeedAsync(10, locked: true);

        Assert.Equal((int)PacketError.GuildDonationNotEnoughMeterial, await DonateAsync());
        Assert.Equal(15, await CountAsync());
        Assert.Equal(0, await RewardAsync());
    }

    [GameDataFact]
    public async Task Unlocked_stacks_pay_the_donation()
    {
        if (!TablesLoaded()) return;

        await SeedAsync(6, locked: false);
        await SeedAsync(6, locked: false);
        await SeedAsync(10, locked: true);

        Assert.Equal(0, await DonateAsync());
        Assert.Equal(12, await CountAsync());
        Assert.True(await RewardAsync() > 0);
    }

    [GameDataFact]
    public async Task The_stacks_a_donation_used_are_sent()
    {
        if (!TablesLoaded()) return;

        await SeedAsync(6, locked: false);
        await SeedAsync(6, locked: false);

        Assert.Equal(0, await DonateAsync());

        var left = _client.Received<_packet_s_change_item_stack>(PacketType.GameClientChangeItemStack)
            .Sum(change => change.ItemInfo.Itemcount);
        Assert.Equal(await CountAsync(), left);
        Assert.Equal(2, _client.Received<_packet_s_change_item_stack>(PacketType.GameClientChangeItemStack).Count);
    }

    [GameDataFact]
    public async Task A_building_step_is_not_paid_with_locked_items()
    {
        if (!TablesLoaded()) return;

        await SeedAsync(10, locked: true);
        string[] columns = ["NeedType01", "NeedID01", "NeedCount01"];
        var index = columns.Select((column, position) => (column, position)).ToDictionary(p => p.column, p => p.position);
        var step = new CsvRow([GreatBuildingService.NeedTypeItem.ToString(), DonatedItem.ToString(), "10"], index);

        var paid = true;
        await _client.RunAsync<GreatBuildingService>(async (buildings, _) =>
        {
            paid = await buildings.PayAsync(_characterId, step) is not null;
            await buildings.SaveAsync();
        });

        Assert.False(paid);
        Assert.Equal(10, await CountAsync());
    }
}
