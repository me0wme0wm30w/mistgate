using Mistgate.Domain.Content;
using Mistgate.Game.Characters;
using Mistgate.Game.Rewards;
using Mistgate.Protocol;

namespace Mistgate.Game.Shops;

/// <summary>Cash bag: pending cash-shop purchases, their delivery and gifting to other characters (with gift history).</summary>
public sealed class CashbagService(ContentProgressService progress, UiShopService uiShop)
{
    private const int GiftHistoryLimit = 100;

    /// <summary>Record a cash purchase as a pending cash-bag entry; returns its pay id.</summary>
    public async Task<long> AddCashbagAsync(long characterId, long goodsId, int count)
    {
        var payId = UnixTime.Now * 1000 + Random.Shared.Next(1000);

        var entry = await progress.GetAsync(characterId, ContentKinds.Cashbag, payId);
        entry.Value = goodsId;
        entry.Value2 = Math.Max(1, count);
        entry.Time = UnixTime.Now;
        ContentProgressService.Touch(entry);

        await progress.SaveAsync();

        return payId;
    }

    /// <summary>Deliver one pending cash-bag entry (free) and remove it.</summary>
    public async Task<(int Result, RewardBag Bag)> TakeCashbagAsync(long characterId, long payId)
    {
        var entry = await progress.FindAsync(characterId, ContentKinds.Cashbag, payId);
        if (entry is null)
        {
            return ((int)PacketError.ShopNotBuyId, new RewardBag());
        }

        progress.Remove(entry);

        var purchase = await uiShop.BuyUiAsync(characterId, entry.Value, (int)entry.Value2);

        return (purchase.Result, purchase.Bag);
    }

    public Task<List<ContentProgress>> CashbagAsync(long characterId) =>
        progress.ListAsync(characterId, ContentKinds.Cashbag);

    /// <summary>GAME_CLIENT_CHARACTER_CASHBAG_DATA push with every pending entry.</summary>
    public async Task<GAME_CLIENT_CHARACTER_CASHBAG_DATA> CashbagDataAsync(long characterId)
    {
        var pending = await CashbagAsync(characterId);

        var message = new GAME_CLIENT_CHARACTER_CASHBAG_DATA { IsEnd = true };
        message.CashbagInfo.AddRange(pending.Select(entry => new _character_cashbag_info
        {
            GoodsId = (int)entry.Value,
            InsertTime = entry.Time,
            PayId = entry.Key,
            PaySecondId = 0,
        }));

        return message;
    }

    /// <summary>Gift history rows (sent or received).</summary>
    public async Task<List<_gift_cashbag_history>> GiftHistoryAsync(long characterId, string kind)
    {
        var history = await progress.ListAsync(characterId, kind);

        return history
            .OrderByDescending(gift => gift.Time)
            .Take(GiftHistoryLimit)
            .Select(gift => new _gift_cashbag_history
            {
                GiftTime = (ulong)gift.Time,
                ShopGoodsId = (int)gift.Value,
                CharacterName = gift.Data,
            })
            .ToList();
    }

    /// <summary>Move pending cash-bag entries to another character as gifts.</summary>
    public async Task<List<_cashbag_index>> SendGiftAsync(
        long characterId,
        long targetId,
        string senderName,
        string targetName,
        IEnumerable<_cashbag_index> entries)
    {
        var sent = new List<_cashbag_index>();

        foreach (var index in entries)
        {
            var entry = await progress.FindAsync(characterId, ContentKinds.Cashbag, index.PayId);
            if (entry is null || targetId <= 0 || targetId == characterId)
            {
                continue;
            }

            await GiftEntryAsync(entry, characterId, targetId, senderName, targetName);
            sent.Add(index);
        }

        await progress.SaveAsync();

        return sent;
    }

    /// <summary>The entry moves to the target's cash bag; both sides get a gift history row.</summary>
    private async Task GiftEntryAsync(ContentProgress entry, long senderId, long targetId, string senderName, string targetName)
    {
        var now = UnixTime.Now;

        var gifted = await progress.GetAsync(targetId, ContentKinds.Cashbag, entry.Key);
        gifted.Value = entry.Value;
        gifted.Value2 = entry.Value2;
        gifted.Time = now;
        gifted.Data = senderName;

        var sentRecord = await progress.GetAsync(senderId, ContentKinds.GiftSent, entry.Key);
        sentRecord.Value = entry.Value;
        sentRecord.Value2 = targetId;
        sentRecord.Time = now;
        sentRecord.Data = targetName;

        var receivedRecord = await progress.GetAsync(targetId, ContentKinds.GiftReceived, entry.Key);
        receivedRecord.Value = entry.Value;
        receivedRecord.Value2 = senderId;
        receivedRecord.Time = now;
        receivedRecord.Data = senderName;

        progress.Remove(entry);
    }
}
