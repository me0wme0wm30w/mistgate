using Mistgate.Domain.Characters;
using Mistgate.Game.Costs;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Guild;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Guilds;

/// <summary>
/// A money donation into the guild funds (GUILD_MONEY_EXCHANGE 101: copper to funds at 100 %, a contribution reward of
/// the same amount): the reply holds only the result, so the member's copper and reward balances follow as COST_INFO.
/// </summary>
public sealed class GuildCostExchangeTests : IAsyncLifetime
{
    private const int GuildFunds = 92;
    private const int ContributionReward = 17;

    private TestServer _server = null!;
    private TestClient _client = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        var (characterId, _) = await GuildFixtures.MemberAsync(_server);
        _client = _server.Connect(characterId);
        await _server.WithDbAsync(db =>
        {
            db.Currencies.Add(new CharacterCurrency { CharacterId = characterId, CostSubType = MoneyId.Copper, Amount = 10_000 });

            return db.SaveChangesAsync();
        });
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    [GameDataFact]
    public async Task A_donation_sends_the_balances_it_changed()
    {
        await _client.SendAsync<GuildCostExchangeHandler>(new CLIENT_GAME_GUILD_COST_EXCHANGE
        {
            SendCostType = MoneyId.Copper,
            ExchangeCostType = GuildFunds,
            CostValue = 1_000,
        });

        Assert.Equal(0, _client.Received<GAME_CLIENT_GUILD_COST_EXCHANGE>(PacketType.GameClientGuildCostExchange).Single().Result);
        var balances = _client.Received<_packet_s_cost_info>(PacketType.GameClientCostInfo).Single().CostInfo
            .ToDictionary(cost => cost.CostSubType, cost => cost.CurrentValue);
        Assert.Equal(9_000, balances[MoneyId.Copper]);
        Assert.Equal(1_000, balances[ContributionReward]);
    }
}
