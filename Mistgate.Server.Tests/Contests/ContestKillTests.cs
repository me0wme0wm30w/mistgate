using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Mail;
using Mistgate.Domain.PlayerKill;
using Mistgate.Game.Arena;
using Mistgate.Game.Combat;
using Mistgate.Game.Instances;
using Mistgate.Game.Items;
using Mistgate.Game.Party;
using Mistgate.Game.PlayerKill;
using Mistgate.Game.World;
using Mistgate.Protocol;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;
using static Mistgate.Server.Tests.Contests.ContestPlayers;

namespace Mistgate.Server.Tests.Contests;

/// <summary>
/// A kill inside a team fight is no player kill: no bounty, no PK history, no player-kill counters (the same rule that
/// keeps it free of alignment consequences).
/// </summary>
public sealed class ContestKillTests : IAsyncLifetime
{
    private const int BestOfThree = 100020;
    private const int PlayersKilled = 3601;

    private TestServer _server = null!;
    private TestClient _alpha = null!;
    private TestClient _beta = null!;
    private bool _populated;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _populated = _server.Get<ArenaRulesRegistry>().Find(BestOfThree) is not null;
        if (!_populated)
        {
            return;
        }

        _alpha = await LogInAsync(_server, 100);
        _beta = await LogInAsync(_server, 100);
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private ArenaMatchRegistry Matches => _server.Get<ArenaMatchRegistry>();

    private PlayerEntity Player(TestClient client) => _server.Get<WorldService>().Find(client.CharacterId)!;

    [GameDataFact]
    public async Task A_kill_inside_a_team_fight_pays_no_bounty_and_counts_no_player_kill()
    {
        if (!_populated) return;

        await PlaceBountyAsync(_beta);
        await FormAsync(_server, PartyCapacity.BattleFieldStageType, [_alpha], [_beta]);
        await ContestPlayers.StartAsync(_alpha, BestOfThree);
        await ArriveAsync(_alpha);
        await ArriveAsync(_beta);

        var match = Matches.Of(_alpha.CharacterId)!;
        var zone = _server.Get<InstanceRegistry>().Find(match.Uid)!.Zone;
        await Matches.StepAsync(match.PhaseEndsAt);

        var victim = Player(_beta);
        victim.WantedUntil = DateTime.UtcNow.AddHours(1);
        victim.SetHp(0);
        await _server.Get<PlayerDeathRegistry>().PlayerDiedAsync(zone, victim, EntityTypes.User, (ulong)_alpha.CharacterId);

        Assert.Equal(1, match.Wins(1));
        Assert.Equal(0, await CounterAsync(_server, _alpha.CharacterId, PlayersKilled));
        Assert.Empty(await _server.WithDbAsync(db => db.Set<PlayerKillHistory>().AsNoTracking().ToListAsync()));
        Assert.Empty(await _server.WithDbAsync(db => db.Set<MailMessage>()
            .AsNoTracking()
            .Where(mail => mail.ReceiverId == _alpha.CharacterId)
            .ToListAsync()));
        Assert.Single(await _server.WithDbAsync(db => db.Set<PlayerKillWanted>().AsNoTracking().ToListAsync()));
    }

    /// <summary>A third character puts a bounty on <paramref name="target"/>.</summary>
    private async Task PlaceBountyAsync(TestClient target)
    {
        var registrant = await LogInAsync(_server, 50);
        var rules = _server.Get<WantedRulesRegistry>();

        await registrant.RunAsync<InventoryService>(async (inventory, _) =>
        {
            await inventory.AddCurrencyAsync(registrant.CharacterId, rules.PrizeType, 1_000_000);
            await inventory.AddCurrencyAsync(registrant.CharacterId, rules.RegistrationCostType, 1_000_000);
            await inventory.SaveAsync();
        });

        await registrant.RunAsync<WantedBountyService>(async (bounties, _) =>
            Assert.Equal(0, (await bounties.RegisterAsync(registrant.CharacterId, target.CharacterId, rules.PrizeType,
                rules.MinPrize)).Error));
    }
}
