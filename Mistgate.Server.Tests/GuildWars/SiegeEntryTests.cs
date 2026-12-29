using Microsoft.Extensions.DependencyInjection;
using Mistgate.Config;
using Mistgate.Game.GuildWars;
using Mistgate.Game.GuildWars.Siege;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Zone;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.GuildWars;

/// <summary>
/// CLIENT_GAME_ENTER_OCCUPATION_BATTLE_FIELD (60235) = castle siege entry: SiegeId or siege stage id, only at status 5
/// / 6
/// and not in the battle's last 10 minutes; plus the registry's call-off and operator seal flags.
/// </summary>
public sealed class SiegeEntryTests
{
    private static readonly GuildWarSite Siege = new(GuildWarKind.Siege, 10101);

    private static GuildWarSegment Segment(GuildWarPhase phase, long battleEnd = 10_000)
    {
        return new GuildWarSegment(GuildWarKind.Siege, 10101, 1, phase, 0, battleEnd, 0, 0, battleEnd);
    }

    private static long Utc(int year, int month, int day, int hour, int minute)
    {
        return new DateTimeOffset(year, month, day, hour, minute, 0, TimeSpan.Zero).ToUnixTimeSeconds();
    }

    [GameDataTheory]
    [InlineData(10101u)]
    [InlineData(101u)]
    public void Occupation_id_is_the_siege_id_or_its_stage(uint id)
    {
        var siegeRow = SiegeEntryRules.Resolve(TestServer.Data, id);

        Assert.Equal(10101, siegeRow?.Int("SiegeId"));
    }

    [GameDataFact]
    public void Unknown_occupation_id()
    {
        Assert.Null(SiegeEntryRules.Resolve(TestServer.Data, 999));
    }

    [Theory]
    [InlineData(GuildWarPhase.Ready, PacketError.None)]
    [InlineData(GuildWarPhase.Battle, PacketError.None)]
    [InlineData(GuildWarPhase.Idle, PacketError.WarpFailSiegeTime)]
    [InlineData(GuildWarPhase.Application, PacketError.WarpFailSiegeTime)]
    [InlineData(GuildWarPhase.AuctionExtension, PacketError.WarpFailSiegeTime)]
    [InlineData(GuildWarPhase.Matched, PacketError.WarpFailSiegeTime)]
    [InlineData(GuildWarPhase.Ended, PacketError.WarpFailSiegeTime)]
    public void Entry_only_while_ready_or_fighting(GuildWarPhase phase, PacketError expected)
    {
        Assert.Equal(expected, SiegeEntryRules.Check(Segment(phase), 0));
    }

    [Fact]
    public void No_entry_in_the_last_ten_minutes()
    {
        var battle = Segment(GuildWarPhase.Battle, 1000);

        Assert.Equal(PacketError.None, SiegeEntryRules.Check(battle, 400));
        Assert.Equal(PacketError.WarpFailSiegeTime, SiegeEntryRules.Check(battle, 401));
    }

    [Fact]
    public void A_cancelled_siege_cannot_be_entered()
    {
        var cancelled = Segment(GuildWarPhase.Ready) with { Cancelled = true };

        Assert.Equal(PacketError.WarpFailSiegeTime, SiegeEntryRules.Check(cancelled, 0));
    }

    [GameDataFact]
    public async Task Calling_off_a_cycle_shows_status_4_until_the_next_auction()
    {
        await using var server = await TestServer.StartAsync();
        var registry = server.Services.GetRequiredService<GuildWarRegistry>();
        var matched = Utc(2021, 11, 27, 12, 0);
        Assert.Equal(GuildWarStatus.SiegeAttackerDecided, registry.StatusAt(Siege, matched));

        registry.Cancel(registry.Current(Siege, matched));

        Assert.Equal(GuildWarStatus.SiegeCancelled, registry.StatusAt(Siege, matched));
        Assert.Equal(GuildWarStatus.SiegeCancelled, registry.StatusAt(Siege, Utc(2021, 11, 28, 22, 0)));
        Assert.Equal(GuildWarStatus.SiegeAuction, registry.StatusAt(Siege, Utc(2021, 12, 23, 0, 1)));
    }

    [GameDataFact]
    public async Task Sealed_sites_come_from_the_server_config()
    {
        var config = new ServerConfig { GuildWarSealedSites = ["StrongPoint:101", "Plunder:3010", "Siege:10101"] };

        await using var server = await TestServer.StartAsync(config);
        var registry = server.Services.GetRequiredService<GuildWarRegistry>();

        Assert.Equal(GuildWarStatus.StrongPointSealed, registry.StatusOf(GuildWarKind.StrongPoint, 101));
        Assert.Equal(GuildWarStatus.PlunderMaintenance, registry.StatusOf(GuildWarKind.Plunder, 3010));
        Assert.NotEqual(GuildWarStatus.StrongPointSealed, registry.StatusOf(GuildWarKind.StrongPoint, 102));

        // Only strong points, dark altars and plunders can be sealed.
        Assert.False(registry.IsSealed(Siege));
    }

    [GameDataTheory]
    [InlineData(999u, PacketError.SiegeFailByInvalidReqInStatus)]
    [InlineData(10101u, PacketError.WarpFailSiegeTime)]
    public async Task Handler_refuses_with_warp_fail(uint occupationId, PacketError reason)
    {
        await using var server = await TestServer.StartAsync();
        var registry = server.Services.GetRequiredService<GuildWarRegistry>();

        // Whatever the real clock says, the siege is not at status 5 / 6 now.
        registry.Cancel(registry.Current(Siege));

        var client = server.Connect(await server.CreateCharacterAsync());
        var request = new CLIENT_GAME_ENTER_OCCUPATION_BATTLE_FIELD { OccupationId = occupationId };

        await client.SendAsync<EnterOccupationBattleFieldHandler>(request);

        var fail = Assert.Single(client.Received<_packet_game_client_warp_fail>(PacketType.GameClientWarpFail));
        Assert.Equal((int)reason, fail.FailReason);
        Assert.Equal((ulong)client.CharacterId, fail.WarpUserUid);
    }
}
