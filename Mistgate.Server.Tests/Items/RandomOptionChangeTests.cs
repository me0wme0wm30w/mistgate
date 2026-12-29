using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Items;
using Mistgate.Game.Costs;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Item;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Items;

/// <summary>
/// Random option change through CLIENT_GAME_CHANGE_OPTION_ITEM on weapon 200101010 (grade 3, tier 1, three options from
/// group 1005). ITEM_OPTION_GRADE row 31 prices it at 6000 copper, 2000 darksteel and two option stones (use id
/// 521000001); its lock group 301 allows two locked slots for 20 / 50 gold and no special change at all.
/// </summary>
public sealed class RandomOptionChangeTests : IAsyncLifetime
{
    private const int Weapon = 200101010;
    private const int OptionStone = 521100001;
    private const int OneLockGold = 20;
    private const int TwoLocksGold = 50;

    private static readonly (int Type, int Value)[] Current = [(30, 111), (31, 222), (32, 333)];

    private GrowthTestBed _bed = null!;
    private long _weapon;

    public async Task InitializeAsync()
    {
        _bed = await GrowthTestBed.StartAsync();
        _weapon = await _bed.SeedItemAsync(Weapon);

        await _bed.Server.WithDbAsync(async db =>
        {
            var item = await db.Items.FindAsync(_weapon);
            item!.RandomOptions = Current.Select(option => new ItemOption { Type = option.Type, Value = option.Value }).ToList();
            await db.SaveChangesAsync();
        });
    }

    public async Task DisposeAsync() => await _bed.DisposeAsync();

    private async Task PayableAsync(long gold = 0)
    {
        await _bed.SeedItemAsync(OptionStone, count: 5);
        await _bed.SeedCurrencyAsync(MoneyId.Copper, 10000);
        await _bed.SeedCurrencyAsync(MoneyId.Darksteel, 5000);

        if (gold > 0)
        {
            await _bed.SeedCurrencyAsync(MoneyId.Gold, gold);
        }
    }

    private async Task<GAME_CLIENT_CHANGE_OPTION_ITEM> ChangeAsync(bool special = false, params int[] locks)
    {
        var request = new CLIENT_GAME_CHANGE_OPTION_ITEM { ItemUid = (ulong)_weapon, IsSpecial = special };
        request.LockOptionSlotList.AddRange(locks);

        _bed.Client.ClearSent();
        await _bed.Client.SendAsync<ChangeOptionItemHandler>(request);

        return Assert.Single(_bed.Client.Received<GAME_CLIENT_CHANGE_OPTION_ITEM>(PacketType.GameClientChangeOptionItem));
    }

    private Task<PendingItemReroll?> PendingAsync()
    {
        return _bed.Server.WithDbAsync(db => db.Set<PendingItemReroll>()
            .AsNoTracking()
            .SingleOrDefaultAsync(pending => pending.CharacterId == _bed.CharacterId));
    }

    private async Task AssertUnchangedAsync(long copper, long darksteel, int stones, long gold)
    {
        Assert.Equal(copper, await _bed.CurrencyAsync(MoneyId.Copper));
        Assert.Equal(darksteel, await _bed.CurrencyAsync(MoneyId.Darksteel));
        Assert.Equal(gold, await _bed.CurrencyAsync(MoneyId.Gold));
        Assert.Equal(stones, await _bed.CountItemAsync(OptionStone));
        Assert.Null(await PendingAsync());
    }

    [GameDataFact]
    public async Task A_change_pays_the_grade_price_and_reports_it()
    {
        await PayableAsync();

        var reply = await ChangeAsync();

        Assert.Equal(0u, reply.Result);
        Assert.Equal(3, reply.RandomOptionList.Count);
        Assert.Equal(4000, await _bed.CurrencyAsync(MoneyId.Copper));
        Assert.Equal(3000, await _bed.CurrencyAsync(MoneyId.Darksteel));
        Assert.Equal(3, await _bed.CountItemAsync(OptionStone));

        Assert.Contains(reply.CostInfo, cost => cost.CostSubType == MoneyId.Copper && cost.CurrentValue == 4000);
        Assert.Contains(reply.CostInfo, cost => cost.CostSubType == MoneyId.Darksteel && cost.CurrentValue == 3000);
        Assert.Equal(3, Assert.Single(reply.DelItemList).Itemcount);
        Assert.NotNull(await PendingAsync());
    }

    [GameDataFact]
    public async Task Without_enough_currency_the_change_is_refused_and_nothing_changes()
    {
        await _bed.SeedItemAsync(OptionStone, count: 5);
        await _bed.SeedCurrencyAsync(MoneyId.Copper, 5999);
        await _bed.SeedCurrencyAsync(MoneyId.Darksteel, 5000);

        var reply = await ChangeAsync();

        Assert.Equal((uint)PacketError.ItemSmallCostValue, reply.Result);
        Assert.Empty(reply.RandomOptionList);
        Assert.Empty(reply.CostInfo);
        Assert.Empty(reply.DelItemList);
        await AssertUnchangedAsync(5999, 5000, 5, 0);
    }

    [GameDataFact]
    public async Task Without_the_lock_price_a_locked_change_is_refused_and_nothing_changes()
    {
        await PayableAsync(gold: TwoLocksGold - 1);

        var reply = await ChangeAsync(false, 1, 3);

        Assert.Equal((uint)PacketError.ItemSmallCostValue, reply.Result);
        await AssertUnchangedAsync(10000, 5000, 5, TwoLocksGold - 1);
    }

    [GameDataFact]
    public async Task Locked_slots_keep_their_options_and_add_the_lock_price()
    {
        await PayableAsync(gold: 100);

        var reply = await ChangeAsync(false, 1, 3);

        Assert.Equal(0u, reply.Result);
        Assert.Equal(100 - TwoLocksGold, await _bed.CurrencyAsync(MoneyId.Gold));
        Assert.Equal(4000, await _bed.CurrencyAsync(MoneyId.Copper));
        Assert.Contains(reply.CostInfo, cost => cost.CostSubType == MoneyId.Gold && cost.CurrentValue == 100 - TwoLocksGold);

        var options = reply.RandomOptionList;
        Assert.Equal(3, options.Count);
        Assert.Equal((30u, 111u), (options[0].Type, options[0].Value));
        Assert.Equal((32u, 333u), (options[2].Type, options[2].Value));
        Assert.DoesNotContain(options[1].Type, new uint[] { 30, 32 });
    }

    [GameDataFact]
    public async Task One_locked_slot_costs_the_one_lock_price()
    {
        await PayableAsync(gold: 100);

        var reply = await ChangeAsync(false, 2);

        Assert.Equal(0u, reply.Result);
        Assert.Equal(100 - OneLockGold, await _bed.CurrencyAsync(MoneyId.Gold));
        Assert.Equal((31u, 222u), (reply.RandomOptionList[1].Type, reply.RandomOptionList[1].Value));
        Assert.Equal(2, reply.RandomOptionList.Count(option => option.Type != 31));
    }

    [GameDataTheory]
    [InlineData(1, 2, 3)]
    [InlineData(2, 2)]
    [InlineData(4)]
    [InlineData(0)]
    public async Task Too_many_repeated_or_unknown_lock_slots_are_refused(params int[] locks)
    {
        await PayableAsync(gold: 1000);

        var reply = await ChangeAsync(false, locks);

        Assert.Equal((uint)PacketError.ItemMatchMaintype, reply.Result);
        await AssertUnchangedAsync(10000, 5000, 5, 1000);
    }

    [GameDataFact]
    public async Task A_special_change_with_locks_is_refused()
    {
        await PayableAsync(gold: 1000);

        var reply = await ChangeAsync(true, 1);

        Assert.Equal((uint)PacketError.ItemMatchMaintype, reply.Result);
        await AssertUnchangedAsync(10000, 5000, 5, 1000);
    }

    [GameDataFact]
    public async Task The_pending_change_reports_its_locked_slots_and_deciding_keeps_the_options()
    {
        await PayableAsync(gold: 100);
        var changed = await ChangeAsync(false, 1, 3);

        _bed.Client.ClearSent();
        await _bed.Client.SendAsync<GetChangeOptionHandler>(new CLIENT_GAME_GET_CHANGE_OPTION());
        var pending = Assert.Single(_bed.Client.Received<GAME_CLIENT_GET_CHANGE_OPTION>(PacketType.GameClientGetChangeOption));

        Assert.Equal((ulong)_weapon, pending.ItemUid);
        Assert.Equal(new[] { 1, 3 }, pending.LockOptionSlotList);
        Assert.Equal(changed.RandomOptionList, pending.RandomOptionList);

        await _bed.Client.SendAsync<DecideChangeOptionHandler>(
            new CLIENT_GAME_DECIDE_CHANGE_OPTION { ItemUid = (ulong)_weapon, IsNewOption = true });

        var kept = (await _bed.ItemAsync(_weapon))!.RandomOptions;
        Assert.Equal(changed.RandomOptionList.Select(option => (int)option.Type), kept.Select(option => option.Type));
        Assert.Equal((30, 111), (kept[0].Type, kept[0].Value));
    }
}
