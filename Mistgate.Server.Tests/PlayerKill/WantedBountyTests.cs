using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Characters;
using Mistgate.Domain.Mail;
using Mistgate.Domain.PlayerKill;
using Mistgate.Game.Combat;
using Mistgate.Game.Items;
using Mistgate.Game.PlayerKill;
using Mistgate.Game.World;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Pk;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.PlayerKill;

/// <summary>
/// The wanted list from PK_SYSTEM: registration limits and costs, the prize paid to the hunter who kills the target (less
/// the commission, by the bounty reward mail), and expired bounties refunded to their registrants.
/// </summary>
public sealed class WantedBountyTests : IAsyncLifetime
{
    private const int FieldStage = 101003010;

    private TestServer _server = null!;
    private TestClient _registrant = null!;
    private TestClient _target = null!;
    private TestClient _hunter = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _registrant = _server.Connect(await _server.CreateCharacterAsync(level: 50));
        _target = _server.Connect(await _server.CreateCharacterAsync(level: 50));
        _hunter = _server.Connect(await _server.CreateCharacterAsync(level: 50));

        await _registrant.RunAsync<InventoryService>(async (inventory, _) =>
        {
            await inventory.AddCurrencyAsync(_registrant.CharacterId, Rules.PrizeType, 1_000_000);
            await inventory.AddCurrencyAsync(_registrant.CharacterId, Rules.RegistrationCostType, 1_000_000);
            await inventory.SaveAsync();
        });
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private WantedRulesRegistry Rules => _server.Get<WantedRulesRegistry>();

    private async Task<PlayerKillWantedResult> RegisterAsync(int prizeType, long prize)
    {
        PlayerKillWantedResult? result = null;
        await _registrant.RunAsync<WantedBountyService>(async (bounties, _) =>
            result = await bounties.RegisterAsync(_registrant.CharacterId, _target.CharacterId, prizeType, prize));

        return result!;
    }

    private Task<List<MailMessage>> MailsAsync(long receiverId) =>
        _server.WithDbAsync(db => db.Set<MailMessage>()
            .AsNoTracking()
            .Include(mail => mail.Attachments)
            .Where(mail => mail.ReceiverId == receiverId)
            .ToListAsync());

    private Task<List<PlayerKillWanted>> BountiesAsync() =>
        _server.WithDbAsync(db => db.Set<PlayerKillWanted>().AsNoTracking().ToListAsync());

    [GameDataFact]
    public async Task A_bounty_follows_the_table_currency_and_range()
    {
        async Task<PacketError> ErrorOf(int prizeType, long prize) => (PacketError)(await RegisterAsync(prizeType, prize)).Error;

        Assert.Equal(PacketError.PkWantedNotMatchedBountyCostType, await ErrorOf(Rules.PrizeType + 1, Rules.MinPrize));
        Assert.Equal(PacketError.PkWantedLessThanMinimumBountyCost, await ErrorOf(Rules.PrizeType, Rules.MinPrize - 1));
        Assert.Equal(PacketError.PkWantedGreaterThanMaximumBountyCost, await ErrorOf(Rules.PrizeType, Rules.MaxPrize + 1));

        Assert.Empty(await BountiesAsync());
    }

    [GameDataFact]
    public async Task Registering_pays_prize_and_fee_and_tells_the_target()
    {
        var registration = await RegisterAsync(Rules.PrizeType, Rules.MinPrize);

        Assert.Equal(0, registration.Error);
        Assert.True(registration.New);
        Assert.Contains(registration.Costs, cost => cost.CostSubType == Rules.PrizeType);

        var bounty = Assert.Single(await BountiesAsync());
        Assert.Equal(Rules.Duration, bounty.EndsAt - bounty.CreatedAt);
        Assert.Equal(TimeSpan.FromMinutes(720), Rules.Duration);

        var notice = Assert.Single(await MailsAsync(_target.CharacterId));
        Assert.Empty(notice.Attachments);
    }

    [GameDataFact]
    public async Task A_target_carries_one_bounty_at_a_time()
    {
        Assert.Equal(0, (await RegisterAsync(Rules.PrizeType, Rules.MinPrize)).Error);

        var second = await RegisterAsync(Rules.PrizeType, Rules.MaxPrize);

        Assert.Equal((int)PacketError.PkAlreadyBountyCharacter, second.Error);
        Assert.Empty(second.Costs);
        Assert.Single(await BountiesAsync());
    }

    [GameDataFact]
    public async Task The_hunter_who_kills_the_target_receives_the_prize_less_the_commission()
    {
        await RegisterAsync(Rules.PrizeType, Rules.MaxPrize);

        // the kill and the world entry's background work both read the profiles: create them up front
        await _server.WithDbAsync(db =>
        {
            db.Set<CharacterProfile>().AddRange(
                new CharacterProfile { CharacterId = _target.CharacterId },
                new CharacterProfile { CharacterId = _hunter.CharacterId });

            return db.SaveChangesAsync();
        });

        await _target.EnterWorldAsync(FieldStage, 0, 0);
        await _hunter.EnterWorldAsync(FieldStage, 100, 0);
        var world = _server.Get<WorldService>();
        var victim = world.Find(_target.CharacterId)!;
        victim.Hp = 0;
        _target.ClearSent();

        await _server.Get<PlayerDeathRegistry>()
            .PlayerDiedAsync(world.ZoneOf(victim)!, victim, EntityTypes.User, (ulong)_hunter.CharacterId);

        Assert.Empty(await BountiesAsync());

        var reward = Assert.Single(await MailsAsync(_hunter.CharacterId));
        var prize = Assert.Single(reward.Attachments);
        Assert.Equal(Rules.PrizeType, prize.Index);
        Assert.Equal(Rules.AfterCommission(Rules.MaxPrize), prize.Count);
        Assert.Equal(victim.Name, reward.WantedName);
        Assert.True(Rules.CommissionRate > 0);

        var informs = _target.Received<GAME_CLIENT_PK_INFORM_MODIRY_WANTED_STATE>(
            PacketType.GameClientPkInformModiryWantedState);
        Assert.Equal(PkStateService.NotWantedState, informs.Last().WantedState);
    }

    [GameDataFact]
    public async Task An_expired_bounty_goes_back_to_its_registrant()
    {
        await RegisterAsync(Rules.PrizeType, Rules.MinPrize);

        var expired = 0;
        await _registrant.RunAsync<WantedBountyService>(async (bounties, _) =>
        {
            Assert.Equal(0, await bounties.ExpireAsync(DateTime.UtcNow.AddMinutes(1)));
            expired = await bounties.ExpireAsync(DateTime.UtcNow + Rules.Duration + TimeSpan.FromMinutes(1));
        });

        Assert.Equal(1, expired);
        Assert.Empty(await BountiesAsync());

        var refund = Assert.Single(await MailsAsync(_registrant.CharacterId));
        var prize = Assert.Single(refund.Attachments);
        Assert.Equal(Rules.MinPrize, prize.Count);
        Assert.NotEmpty(refund.WantedName);
    }

    private async Task<ulong> PkEventAsync(TimeSpan ago)
    {
        var at = DateTime.UtcNow - ago;
        await _server.WithDbAsync(db =>
        {
            db.Set<PlayerKillHistory>().Add(new PlayerKillHistory
            {
                CharacterId = _registrant.CharacterId,
                OpponentId = _target.CharacterId,
                OpponentName = "target",
                At = at,
            });

            return db.SaveChangesAsync();
        });

        return (ulong)new DateTimeOffset(at, TimeSpan.Zero).ToUnixTimeSeconds();
    }

    [GameDataFact]
    public async Task A_bounty_on_a_pk_opponent_can_be_offered_only_shortly_after_the_event()
    {
        var oldEvent = await PkEventAsync(Rules.ActionWindow + TimeSpan.FromMinutes(1));
        var offer = new CLIENT_GAME_PK_OFFER_A_REWARD
        {
            EventTime = oldEvent,
            TargetUid = (ulong)_target.CharacterId,
            RewardCost = (ulong)Rules.MinPrize,
        };

        await _registrant.SendAsync<PkOfferARewardHandler>(offer);
        await _registrant.SendAsync<PkTraceablilityCheckHandler>(
            new CLIENT_GAME_PK_TRACEABLILITY_CHECK { EventTime = oldEvent, TargetUid = (ulong)_target.CharacterId });

        var refused = Assert.Single(_registrant.Received<GAME_CLIENT_PK_WANTED_REGISTER>(PacketType.GameClientPkWantedRegister));
        Assert.Equal((uint)PacketError.PkWantedNotRegisterUser, refused.Result);
        var untracked = Assert.Single(_registrant.Received<GAME_CLIENT_PK_TRACEABLILITY_CHECK>(
            PacketType.GameClientPkTraceablilityCheck));
        Assert.Equal((uint)PacketError.PkUntrackableStateCharacter, untracked.Result);

        _registrant.ClearSent();
        offer.EventTime = await PkEventAsync(TimeSpan.FromMinutes(1));
        await _registrant.SendAsync<PkOfferARewardHandler>(offer);

        var accepted = Assert.Single(_registrant.Received<GAME_CLIENT_PK_WANTED_REGISTER>(PacketType.GameClientPkWantedRegister));
        Assert.Equal(0u, accepted.Result);
        Assert.Equal(TimeSpan.FromSeconds(1800), Rules.ActionWindow);
    }
}
