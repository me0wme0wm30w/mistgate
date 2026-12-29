using Microsoft.EntityFrameworkCore;
using Mistgate.Config;
using Mistgate.Domain.Items;
using Mistgate.Domain.Mail;
using Mistgate.Game.Costs;
using Mistgate.Game.Items;
using Mistgate.Game.Rewards;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Items;

/// <summary>
/// RewardService grants on real ITEM rows: money vs item ids, stacking within a request, and the bag-full rule (an item
/// that needs a new slot when every backpack slot is taken is mailed instead).
/// </summary>
public sealed class RewardGrantTests : IAsyncLifetime
{
    /// <summary>ITEM 501100011: stackable.</summary>
    private const int Stackable = 501100011;

    /// <summary>ITEM 200101000: equipment, one slot per unit.</summary>
    private const int Equipment = 200101000;

    private TestServer _server = null!;

    private long _characterId;

    private TestClient _client = null!;

    public async Task InitializeAsync() => await StartAsync(new ServerConfig());

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private async Task StartAsync(ServerConfig config)
    {
        _server = await TestServer.StartAsync(config);
        _characterId = await _server.CreateCharacterAsync();
        _client = _server.Connect(_characterId);
    }

    private static bool TablesLoaded() => TestServer.Data.Table("ITEM").Find("ItemId", Stackable) is not null;

    private Task FillBackpackAsync(int itemIndex = Equipment, int count = InventoryCapacity.BaseSlots)
    {
        return _server.WithDbAsync(db =>
        {
            var items = Enumerable.Range(0, count)
                .Select(_ => new InventoryItem { CharacterId = _characterId, ItemIndex = itemIndex, StackCount = 1 });
            db.Items.AddRange(items);

            return db.SaveChangesAsync();
        });
    }

    private async Task<RewardBag> GrantAsync(params (long Id, long Count)[] grants)
    {
        var bag = new RewardBag();

        await _client.RunAsync<RewardService>(async (rewards, _) =>
        {
            foreach (var (id, count) in grants)
            {
                await rewards.GrantAsync(_characterId, id, count, bag);
            }

            await rewards.SaveAsync();
        });

        return bag;
    }

    private Task<int> CountOfAsync(int itemIndex)
    {
        return _server.WithDbAsync(db => db.Items
            .Where(item => item.CharacterId == _characterId && item.ItemIndex == itemIndex)
            .SumAsync(item => item.StackCount));
    }

    [GameDataTheory]
    [InlineData(1, false)]
    [InlineData(MoneyId.Copper, true)]
    [InlineData(99_999, true)]
    [InlineData(100_000, false)]
    [InlineData(Stackable, false)]
    public void Small_ids_are_money_and_the_rest_are_items(long id, bool isMoney)
    {
        Assert.Equal(isMoney, RewardService.IsMoney(id));
    }

    [GameDataFact]
    public async Task Money_grants_add_up_in_the_balance_and_in_the_granted_list()
    {
        var bag = await GrantAsync((MoneyId.Copper, 300), (MoneyId.Copper, 200));

        var granted = Assert.Single(bag.GrantedCosts);
        Assert.Equal(500, granted.Value);
        Assert.Equal(500, bag.Costs[MoneyId.Copper].CurrentValue);
    }

    [GameDataFact]
    public async Task Stackable_grants_in_one_request_share_one_stack()
    {
        if (!TablesLoaded()) return;

        var bag = await GrantAsync((Stackable, 3), (Stackable, 4));

        Assert.Single(bag.Items);
        Assert.Equal(7, await CountOfAsync(Stackable));
        Assert.Equal(7, Assert.Single(bag.Granted).Itemcount);
    }

    [GameDataFact]
    public async Task Non_stackable_grants_are_capped_at_one_hundred_units()
    {
        if (!TablesLoaded()) return;

        await GrantAsync((Equipment, 250));

        Assert.Equal(100, await CountOfAsync(Equipment));
    }

    [GameDataFact]
    public async Task With_a_full_bag_equipment_is_mailed_instead()
    {
        if (!TablesLoaded()) return;

        await FillBackpackAsync();

        var bag = await GrantAsync((Equipment, 2));

        Assert.Equal(InventoryCapacity.BaseSlots, await CountOfAsync(Equipment));
        var mailed = Assert.Single(bag.Mailed);
        Assert.Equal((Equipment, 2), (mailed.Itemindex, mailed.Itemcount));
    }

    [GameDataFact]
    public async Task With_one_slot_left_only_the_overflow_is_mailed()
    {
        if (!TablesLoaded()) return;

        await FillBackpackAsync(count: InventoryCapacity.BaseSlots - 1);

        var bag = await GrantAsync((Equipment, 3));

        Assert.Equal(InventoryCapacity.BaseSlots, await CountOfAsync(Equipment));
        Assert.Equal(2, Assert.Single(bag.Mailed).Itemcount);
    }

    [GameDataFact]
    public async Task With_a_full_bag_a_stack_already_owned_still_grows()
    {
        if (!TablesLoaded()) return;

        await FillBackpackAsync(count: InventoryCapacity.BaseSlots - 1);
        await FillBackpackAsync(Stackable, 1);

        var bag = await GrantAsync((Stackable, 5));

        Assert.Empty(bag.Mailed);
        Assert.Equal(6, await CountOfAsync(Stackable));
    }

    [GameDataFact]
    public async Task With_a_full_bag_a_new_stack_is_mailed_and_not_reported_as_granted()
    {
        if (!TablesLoaded()) return;

        await FillBackpackAsync();

        var bag = await GrantAsync((Stackable, 5));

        Assert.Equal(0, await CountOfAsync(Stackable));
        Assert.Equal(5, Assert.Single(bag.Mailed).Itemcount);
        Assert.Empty(bag.Granted);
    }

    [GameDataFact]
    public async Task Bag_full_items_arrive_by_system_mail_after_the_save()
    {
        if (!TablesLoaded()) return;

        await FillBackpackAsync();

        await GrantAsync((Equipment, 2));

        var mail = await WaitForMailAsync();
        var attachment = Assert.Single(mail.Attachments);
        Assert.Equal((Equipment, 2L), (attachment.Index, attachment.Count));
    }

    [GameDataFact]
    public async Task Without_the_mail_on_full_bag_setting_the_bag_has_no_limit()
    {
        if (!TablesLoaded()) return;

        await _server.DisposeAsync();
        await StartAsync(new ServerConfig { MailOnFullBag = false });
        await FillBackpackAsync();

        var bag = await GrantAsync((Equipment, 2));

        Assert.Empty(bag.Mailed);
        Assert.Equal(InventoryCapacity.BaseSlots + 2, await CountOfAsync(Equipment));
    }

    /// <summary>
    /// The bag-full mail is sent in the background once the request saved; wait for it (the generous limit only bounds a
    /// mail that never comes).
    /// </summary>
    private async Task<MailMessage> WaitForMailAsync()
    {
        var deadline = DateTime.UtcNow.AddSeconds(30);

        while (true)
        {
            var mail = await _server.WithDbAsync(db => db.Set<MailMessage>()
                .AsNoTracking()
                .Include(message => message.Attachments)
                .FirstOrDefaultAsync(message => message.ReceiverId == _characterId));

            if (mail is not null || DateTime.UtcNow > deadline)
            {
                return mail ?? throw new TimeoutException("no bag-full mail arrived");
            }

            await Task.Delay(25);
        }
    }
}
