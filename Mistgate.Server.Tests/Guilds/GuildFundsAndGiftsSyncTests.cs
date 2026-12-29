using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Mistgate.Domain.Characters;
using Mistgate.Domain.Guilds;
using Mistgate.Game.Costs;
using Mistgate.Game.Guilds;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Guild;
using Mistgate.Server.Handlers.Game.GuildGift;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Guilds;

/// <summary>
/// The members online see the guild funds change (GAME_CLIENT_GUILD_COST with the guild's balances) and receive the gifts
/// handed to them (GAME_CLIENT_REWARD_GUILD_GIFT) without reopening a window.
/// </summary>
public sealed class GuildFundsAndGiftsSyncTests : IAsyncLifetime
{
    private const int FieldStage = 101003010;
    private const int GuildFunds = 92;

    private TestServer _server = null!;
    private TestClient _master = null!;
    private TestClient _mate = null!;
    private long _guildId;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        var (masterId, guildId) = await GuildFixtures.MemberAsync(_server);
        _guildId = guildId;
        var mateId = await _server.CreateCharacterAsync(level: 60);
        await _server.WithDbAsync(db =>
        {
            db.Set<GuildMember>().Add(new GuildMember
            {
                CharacterId = mateId,
                GuildId = guildId,
                Grade = GuildService.GradeMember,
                JoinedAt = DateTime.UtcNow.AddHours(-48),
            });
            db.Currencies.Add(new CharacterCurrency { CharacterId = masterId, CostSubType = MoneyId.Copper, Amount = 10_000 });

            return db.SaveChangesAsync();
        });

        _master = _server.Connect(masterId);
        _mate = _server.Connect(mateId);
        await _master.EnterWorldAsync(FieldStage, 0, 0, level: 60);
        await _mate.EnterWorldAsync(FieldStage, 5000, 0, level: 60);
        _master.ClearSent();
        _mate.ClearSent();
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    [GameDataFact]
    public async Task A_donation_shows_the_new_funds_to_every_member_online()
    {
        await _master.SendAsync<GuildCostExchangeHandler>(new CLIENT_GAME_GUILD_COST_EXCHANGE
        {
            SendCostType = MoneyId.Copper,
            ExchangeCostType = GuildFunds,
            CostValue = 1_000,
        });

        Assert.All([_master, _mate], member =>
        {
            var funds = member.Received<GAME_CLIENT_GUILD_COST>(PacketType.GameClientGuildCost).Last().GuildCostInfo
                .ToDictionary(cost => cost.CostSubType, cost => cost.CurrentValue);
            Assert.Equal(1_000, funds[GuildFunds]);
        });
    }

    [GameDataFact]
    public async Task The_funds_are_shown_only_once_the_change_is_saved_and_once_per_save()
    {
        await using var scope = _server.Services.CreateAsyncScope();
        var guilds = scope.ServiceProvider.GetRequiredService<GuildService>();

        await guilds.AddCurrencyAsync(_guildId, GuildFunds, 300);
        await guilds.AddCurrencyAsync(_guildId, GuildFunds, 200);
        Assert.Empty(_mate.Received<GAME_CLIENT_GUILD_COST>(PacketType.GameClientGuildCost));

        await guilds.SaveAsync();

        var shown = Assert.Single(_mate.Received<GAME_CLIENT_GUILD_COST>(PacketType.GameClientGuildCost));
        Assert.Equal(500, shown.GuildCostInfo.Single(cost => cost.CostSubType == GuildFunds).CurrentValue);

        await guilds.AddCurrencyAsync(_guildId, GuildFunds, -100);
        await guilds.SaveAsync();

        var after = _mate.Received<GAME_CLIENT_GUILD_COST>(PacketType.GameClientGuildCost);
        Assert.Equal(2, after.Count);
        Assert.Equal(400, after.Last().GuildCostInfo.Single(cost => cost.CostSubType == GuildFunds).CurrentValue);
    }

    [GameDataFact]
    public async Task Opening_the_key_box_hands_the_others_a_gift_they_see_at_once()
    {
        await _server.WithDbAsync(async db =>
        {
            var guild = await db.Set<Guild>().FirstAsync(row => row.Id == _guildId);
            guild.GiftBoxKey = 10_000_000;
            await db.SaveChangesAsync();
        });

        await _master.SendAsync<GuildKeyBoxOpenHandler>(new CLIENT_GAME_GUILD_KEY_BOX_OPEN());

        var gift = Assert.Single(_mate.Received<GAME_CLIENT_REWARD_GUILD_GIFT>(PacketType.GameClientRewardGuildGift));
        Assert.NotEqual(0ul, gift.GuildGiftInfo.GiftUid);
        Assert.Equal((ulong)_master.CharacterId, gift.GuildGiftInfo.SendCharacterUid);
        Assert.Empty(_master.Received<GAME_CLIENT_REWARD_GUILD_GIFT>(PacketType.GameClientRewardGuildGift));
    }
}
