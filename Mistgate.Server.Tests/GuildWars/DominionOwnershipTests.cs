using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Dominions;
using Mistgate.Game.Dominions;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.GuildWars;

/// <summary>DominionOwnershipService: hand-overs, a holder keeping its site, a disbanded guild releasing everything.</summary>
public sealed class DominionOwnershipTests : IAsyncLifetime
{
    private const int DominionId = 1001;
    private const int OtherDominionId = 2001;
    private const long Holder = 41;
    private const long Challenger = 42;

    private TestServer _server = null!;

    private TestClient _client = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _client = _server.Connect(await _server.CreateCharacterAsync());

        await _server.WithDbAsync(db =>
        {
            var occupied = DateTime.UtcNow.AddDays(-3);
            db.Set<Dominion>().Add(new Dominion { Id = DominionId, OwnerGuildId = Holder, OccupiedAt = occupied, ImperialOrder = 3 });
            db.Set<Dominion>().Add(new Dominion { Id = OtherDominionId, OwnerGuildId = Holder, OccupiedAt = occupied });
            db.Set<DominionAppointment>().Add(new DominionAppointment
            {
                DominionId = DominionId,
                Kind = DominionAppointmentKind.OfficialGrade,
                Tid = 2,
                TargetId = 7,
            });
            db.Set<SiegeBid>().Add(new SiegeBid { SiegeTid = 10101, GuildId = Holder, Value = 10 });

            return db.SaveChangesAsync();
        });
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private Task<Dominion> DominionAsync(int id)
    {
        return _server.WithDbAsync(db => db.Set<Dominion>().SingleAsync(dominion => dominion.Id == id));
    }

    private Task RunAsync(Func<DominionOwnershipService, Task> work)
    {
        return _client.RunAsync<DominionOwnershipService>((ownership, _) => work(ownership));
    }

    [GameDataFact]
    public async Task The_holder_taking_its_own_site_again_changes_nothing()
    {
        var before = await DominionAsync(DominionId);
        long previous = 0;

        await RunAsync(async ownership => previous = await ownership.TransferAsync(DominionId, Holder));

        var after = await DominionAsync(DominionId);
        Assert.Equal(Holder, previous);
        Assert.Equal(before.OccupiedAt, after.OccupiedAt);
        Assert.Equal(3, after.ImperialOrder);
        Assert.Equal(1, await _server.WithDbAsync(db => db.Set<DominionAppointment>().CountAsync()));
    }

    [GameDataFact]
    public async Task A_new_holder_starts_a_new_rule()
    {
        long previous = 0;

        await RunAsync(async ownership => previous = await ownership.TransferAsync(DominionId, Challenger));

        var after = await DominionAsync(DominionId);
        Assert.Equal(Holder, previous);
        Assert.Equal(Challenger, after.OwnerGuildId);
        Assert.Equal(0, after.ImperialOrder);
        Assert.Equal(0, await _server.WithDbAsync(db => db.Set<DominionAppointment>().CountAsync()));
    }

    [GameDataFact]
    public async Task A_disbanded_guild_releases_every_site_and_its_bids()
    {
        await RunAsync(ownership => ownership.ReleaseGuildAsync(Holder));

        foreach (var id in new[] { DominionId, OtherDominionId })
        {
            var dominion = await DominionAsync(id);
            Assert.Equal(0, dominion.OwnerGuildId);
            Assert.Null(dominion.OccupiedAt);
        }

        Assert.Equal(0, await _server.WithDbAsync(db => db.Set<SiegeBid>().CountAsync()));
    }
}
