using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Guilds;
using Mistgate.Domain.Items;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Guild;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Guilds;

/// <summary>
/// Guild painting trades through their handlers: an offer must name an open painting event, pieces of its painting and
/// counts the bag can really cover; answering pays exactly the requested pieces.
/// </summary>
public sealed class PaintingGuildTradeTests : IAsyncLifetime
{
    /// <summary>USER_EVENT 20101: the painting event of USER_EVENT_PAINTING 101 (pieces 140620001-140620008).</summary>
    private const int PaintingEvent = 20101;

    private const int OfferedPiece = 140620001;
    private const int WantedPiece = 140620002;

    /// <summary>ITEM 501100011: a stackable item that is not a painting piece.</summary>
    private const int NotAPiece = 501100011;

    private TestServer _server = null!;
    private long _owner;
    private long _answerer;
    private TestClient _ownerClient = null!;
    private TestClient _answererClient = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        (_owner, var guildId) = await GuildFixtures.MemberAsync(_server);
        _answerer = await _server.CreateCharacterAsync(level: 60);
        await _server.WithDbAsync(db =>
        {
            db.Set<GuildMember>().Add(new GuildMember { CharacterId = _answerer, GuildId = guildId, Grade = 3 });

            return db.SaveChangesAsync();
        });

        _ownerClient = _server.Connect(_owner);
        _answererClient = _server.Connect(_answerer);
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private static bool TablesLoaded() => TestServer.Data.Table("USER_EVENT").Find("EventId", PaintingEvent) is not null;

    private Task<long> SeedAsync(long characterId, int itemIndex, int count)
    {
        return _server.WithDbAsync(async db =>
        {
            var item = new InventoryItem { CharacterId = characterId, ItemIndex = itemIndex, StackCount = count };
            db.Items.Add(item);
            await db.SaveChangesAsync();

            return item.Id;
        });
    }

    private Task<int> CountAsync(long characterId, int itemIndex)
    {
        return _server.WithDbAsync(db => db.Items
            .Where(item => item.CharacterId == characterId && item.ItemIndex == itemIndex)
            .SumAsync(item => item.StackCount));
    }

    private Task<int> TradeCountAsync() => _server.WithDbAsync(db => db.Set<PaintingGuildTrade>().CountAsync());

    private async Task<int> OfferAsync(long itemUid, uint count, uint wantedId, uint wantedCount, int eventId = PaintingEvent)
    {
        _ownerClient.ClearSent();
        await _ownerClient.SendAsync<PaintingGuildTradeRegHandler>(new CLIENT_GAME_PAINTING_GUILD_TRADE_REG
        {
            RegItemUid = (ulong)itemUid,
            RegItemCount = count,
            ExchangeItemId = wantedId,
            ExchangeItemCount = wantedCount,
            UserEventId = eventId,
        });

        return _ownerClient.Received<GAME_CLIENT_PAINTING_GUILD_TRADE_REG>(PacketType.GameClientPaintingGuildTradeReg)
            .Single().Result;
    }

    private Task<long> OnlyTradeIdAsync() => _server.WithDbAsync(db => db.Set<PaintingGuildTrade>().Select(t => t.Id).SingleAsync());

    private async Task<int> AnswerAsync(long tradeId, long paymentUid, uint count)
    {
        _answererClient.ClearSent();
        await _answererClient.SendAsync<PaintingGuildTradeExchangeHandler>(new CLIENT_GAME_PAINTING_GUILD_TRADE_EXCHANGE
        {
            PaintingGuildTradeUid = (ulong)tradeId,
            ExchangeItemUid = (ulong)paymentUid,
            ExchangeItemCount = count,
            UserEventId = PaintingEvent,
        });

        return _answererClient.Received<GAME_CLIENT_PAINTING_GUILD_TRADE_EXCHANGE>(
            PacketType.GameClientPaintingGuildTradeExchange).Single().Result;
    }

    [GameDataFact]
    public async Task An_offer_count_that_wraps_negative_is_refused_and_the_stack_is_untouched()
    {
        if (!TablesLoaded()) return;

        var stack = await SeedAsync(_owner, OfferedPiece, 10);

        var result = await OfferAsync(stack, 4293967296u, WantedPiece, 1);

        Assert.NotEqual(0, result);
        Assert.Equal(10, await CountAsync(_owner, OfferedPiece));
        Assert.Equal(0, await TradeCountAsync());
    }

    [GameDataFact]
    public async Task A_requested_count_that_wraps_negative_is_refused()
    {
        if (!TablesLoaded()) return;

        var stack = await SeedAsync(_owner, OfferedPiece, 10);

        var result = await OfferAsync(stack, 1, WantedPiece, 0xFFFFFFFF);

        Assert.NotEqual(0, result);
        Assert.Equal(10, await CountAsync(_owner, OfferedPiece));
        Assert.Equal(0, await TradeCountAsync());
    }

    [GameDataFact]
    public async Task An_offer_of_more_pieces_than_the_stack_holds_is_refused()
    {
        if (!TablesLoaded()) return;

        var stack = await SeedAsync(_owner, OfferedPiece, 10);

        Assert.Equal((int)PacketError.ItemNotEnoughCount, await OfferAsync(stack, 11, WantedPiece, 1));
        Assert.Equal(10, await CountAsync(_owner, OfferedPiece));
    }

    [GameDataTheory]
    [InlineData(0)]
    [InlineData(999999)]
    [InlineData(1007)]
    public async Task An_offer_outside_an_open_painting_event_is_refused(int eventId)
    {
        if (!TablesLoaded()) return;

        var stack = await SeedAsync(_owner, OfferedPiece, 10);

        Assert.NotEqual(0, await OfferAsync(stack, 1, WantedPiece, 1, eventId));
        Assert.Equal(10, await CountAsync(_owner, OfferedPiece));
    }

    [GameDataFact]
    public async Task Only_pieces_of_the_events_painting_can_be_offered_or_requested()
    {
        if (!TablesLoaded()) return;

        var junk = await SeedAsync(_owner, NotAPiece, 10);
        var piece = await SeedAsync(_owner, OfferedPiece, 10);

        Assert.NotEqual(0, await OfferAsync(junk, 1, WantedPiece, 1));
        Assert.NotEqual(0, await OfferAsync(piece, 1, NotAPiece, 1));
        Assert.Equal(0, await TradeCountAsync());
    }

    [GameDataFact]
    public async Task The_open_trade_cap_holds_for_the_event()
    {
        if (!TablesLoaded()) return;

        var stack = await SeedAsync(_owner, OfferedPiece, 10);
        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(0, await OfferAsync(stack, 1, WantedPiece, 1));
        }

        Assert.Equal((int)PacketError.PaintingGuildTradeLimitCount, await OfferAsync(stack, 1, WantedPiece, 1));
        Assert.NotEqual(0, await OfferAsync(stack, 1, WantedPiece, 1, eventId: 999999));
        Assert.Equal(5, await CountAsync(_owner, OfferedPiece));
    }

    [GameDataFact]
    public async Task A_stored_trade_with_a_negative_price_cannot_be_answered()
    {
        if (!TablesLoaded()) return;

        var payment = await SeedAsync(_answerer, WantedPiece, 5);
        var guildId = await _server.WithDbAsync(db => db.Set<GuildMember>()
            .Where(member => member.CharacterId == _owner)
            .Select(member => member.GuildId)
            .SingleAsync());
        await _server.WithDbAsync(db =>
        {
            db.Set<PaintingGuildTrade>().Add(new PaintingGuildTrade
            {
                GuildId = guildId,
                UserEventId = PaintingEvent,
                OwnerCharacterId = _owner,
                RegItemId = OfferedPiece,
                RegItemCount = 1,
                ExchangeItemId = WantedPiece,
                ExchangeItemCount = -1,
            });

            return db.SaveChangesAsync();
        });

        Assert.NotEqual(0, await AnswerAsync(await OnlyTradeIdAsync(), payment, 1));
        Assert.Equal(5, await CountAsync(_answerer, WantedPiece));
        Assert.Equal(0, await CountAsync(_answerer, OfferedPiece));
    }

    [GameDataFact]
    public async Task Answering_a_trade_pays_the_requested_pieces_and_delivers_the_offer()
    {
        if (!TablesLoaded()) return;

        var stack = await SeedAsync(_owner, OfferedPiece, 10);
        var payment = await SeedAsync(_answerer, WantedPiece, 5);
        Assert.Equal(0, await OfferAsync(stack, 2, WantedPiece, 3));

        Assert.Equal(0, await AnswerAsync(await OnlyTradeIdAsync(), payment, 3));

        Assert.Equal(2, await CountAsync(_answerer, WantedPiece));
        Assert.Equal(2, await CountAsync(_answerer, OfferedPiece));
    }

    [GameDataFact]
    public async Task A_cancel_racing_an_answer_lets_only_one_of_them_through()
    {
        if (!TablesLoaded()) return;

        var stack = await SeedAsync(_owner, OfferedPiece, 10);
        var payment = await SeedAsync(_answerer, WantedPiece, 5);
        Assert.Equal(0, await OfferAsync(stack, 2, WantedPiece, 3));
        var tradeId = await OnlyTradeIdAsync();

        // The cancel is held just before it writes; the answer runs to the end meanwhile.
        var pause = new SaveChangesPause(TimeSpan.FromSeconds(2));
        _server.SaveGate.Arm(pause);
        _ownerClient.ClearSent();
        var cancel = Task.Run(() => _ownerClient.SendAsync<PaintingGuildTradeCancelHandler>(
            new CLIENT_GAME_PAINTING_GUILD_TRADE_CANCEL { PaintingGuildTradeUid = (ulong)tradeId, UserEventId = PaintingEvent }));
        await pause.Reached.WaitAsync(TimeSpan.FromSeconds(10));

        var answered = await AnswerAsync(tradeId, payment, 3);
        pause.Release();
        await cancel;
        var cancelled = _ownerClient.Received<GAME_CLIENT_PAINTING_GUILD_TRADE_CANCEL>(
            PacketType.GameClientPaintingGuildTradeCancel).Single().Result;

        Assert.Single(new[] { answered, cancelled }, result => result == 0);
        var offered = await CountAsync(_owner, OfferedPiece) + await CountAsync(_answerer, OfferedPiece);
        Assert.Equal(10, offered);
    }
}
