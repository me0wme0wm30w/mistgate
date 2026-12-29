using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Guilds;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.World.Guild;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Guilds;

/// <summary>
/// Accepting a received alliance request (CLIENT_WORLD_GUILD_ALLIANCE_APPLICANT_AGREE): refused while either guild has
/// declared hostility on the other, like the request itself; accepted otherwise.
/// </summary>
public sealed class GuildAllianceAgreeTests : IAsyncLifetime
{
    private TestServer _server = null!;
    private TestClient _master = null!;
    private long _guildId;
    private long _applicantGuildId;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();

        var (masterId, guildId) = await GuildFixtures.MemberAsync(_server);
        var (_, applicantGuildId) = await GuildFixtures.MemberAsync(_server);
        _master = _server.Connect(masterId);
        _guildId = guildId;
        _applicantGuildId = applicantGuildId;

        await AddRelationAsync(_applicantGuildId, _guildId, GuildRelationKind.AllianceApplicant);
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private Task AddRelationAsync(long guildId, long targetGuildId, GuildRelationKind kind) =>
        _server.WithDbAsync(db =>
        {
            db.Set<GuildRelation>().Add(new GuildRelation { GuildId = guildId, TargetGuildId = targetGuildId, Kind = kind });

            return db.SaveChangesAsync();
        });

    private Task<bool> AlliedAsync() =>
        _server.WithDbAsync(db => db.Set<GuildRelation>().AnyAsync(relation => relation.Kind == GuildRelationKind.Alliance));

    private async Task<int> AgreeAsync()
    {
        var request = new CLIENT_WORLD_GUILD_ALLIANCE_APPLICANT_AGREE { TargetGuildUid = (ulong)_applicantGuildId, IsAgree = true };
        await _master.SendAsync<GuildAllianceApplicantAgreeHandler>(request);

        var reply = _master.Received<WORLD_CLIENT_GUILD_ALLIANCE_APPLICANT_AGREE>(PacketType.WorldClientGuildAllianceApplicantAgree);

        return reply.Last().Result;
    }

    [GameDataFact]
    public async Task An_alliance_request_is_accepted_between_guilds_at_peace()
    {
        Assert.Equal(0, await AgreeAsync());
        Assert.True(await AlliedAsync());
    }

    [GameDataTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task An_alliance_request_is_refused_while_either_guild_is_hostile_to_the_other(bool ourDeclaration)
    {
        var (from, to) = ourDeclaration ? (_guildId, _applicantGuildId) : (_applicantGuildId, _guildId);
        await AddRelationAsync(from, to, GuildRelationKind.Hostility);

        Assert.Equal((int)PacketError.GuildAllianceTargetHostility, await AgreeAsync());
        Assert.False(await AlliedAsync());
    }
}
