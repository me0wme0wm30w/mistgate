using Mistgate.Game.GuildWars;
using Xunit;

namespace Mistgate.Server.Tests.GuildWars;

/// <summary>Wire status of each war per phase.</summary>
public sealed class GuildWarStatusTests
{
    private static GuildWarSegment Segment(GuildWarKind kind, GuildWarPhase phase, int round = 1)
    {
        return new GuildWarSegment(kind, 1, round, phase, 0, 100, 0, 10, 90);
    }

    [Theory]
    [InlineData(GuildWarPhase.Idle, 0)]
    [InlineData(GuildWarPhase.Application, 1)]
    [InlineData(GuildWarPhase.AuctionExtension, 2)]
    [InlineData(GuildWarPhase.Matched, 3)]
    [InlineData(GuildWarPhase.Ready, 5)]
    [InlineData(GuildWarPhase.Battle, 6)]
    [InlineData(GuildWarPhase.Ended, 7)]
    public void Siege_status_follows_the_client_mapper(GuildWarPhase phase, int status)
    {
        var segment = Segment(GuildWarKind.Siege, phase);

        Assert.Equal(status, GuildWarStatus.Of(segment));
    }

    [Theory]
    [InlineData(GuildWarPhase.Matched)]
    [InlineData(GuildWarPhase.Ready)]
    [InlineData(GuildWarPhase.Ended)]
    public void A_siege_without_attacker_shows_cancelled(GuildWarPhase phase)
    {
        var segment = Segment(GuildWarKind.Siege, phase) with { Cancelled = true };

        Assert.Equal(GuildWarStatus.SiegeCancelled, GuildWarStatus.Of(segment));
    }

    [Fact]
    public void Siege_never_sends_8()
    {
        foreach (var phase in Enum.GetValues<GuildWarPhase>())
        {
            foreach (var cancelled in new[] { false, true })
            {
                var segment = Segment(GuildWarKind.Siege, phase) with { Cancelled = cancelled };

                Assert.InRange(GuildWarStatus.Of(segment), 0, 7);
            }
        }
    }

    // Ended goes straight back to protected after the window.
    [Theory]
    [InlineData(GuildWarPhase.Idle, false, false, 2)]
    [InlineData(GuildWarPhase.Idle, true, false, 0)]
    [InlineData(GuildWarPhase.Ready, false, false, 3)]
    [InlineData(GuildWarPhase.Battle, false, false, 3)]
    [InlineData(GuildWarPhase.Ended, false, false, 2)]
    [InlineData(GuildWarPhase.Battle, false, true, 1)]
    [InlineData(GuildWarPhase.Idle, false, true, 1)]
    public void Strong_point_inactive_sealed_protected_battle(
        GuildWarPhase phase,
        bool notOpen,
        bool sealedSite,
        int status)
    {
        var segment = Segment(GuildWarKind.StrongPoint, phase) with { NotOpen = notOpen, Sealed = sealedSite };

        Assert.Equal(status, GuildWarStatus.Of(segment));
    }

    // Ended has no result status: back to idle.
    [Theory]
    [InlineData(GuildWarPhase.Idle, 0)]
    [InlineData(GuildWarPhase.Ready, 1)]
    [InlineData(GuildWarPhase.Battle, 2)]
    [InlineData(GuildWarPhase.Ended, 0)]
    public void Plunder_has_no_end_status(GuildWarPhase phase, int status)
    {
        var segment = Segment(GuildWarKind.Plunder, phase);

        Assert.Equal(status, GuildWarStatus.Of(segment));
    }

    [Fact]
    public void Plunder_special_statuses()
    {
        var kingChanged = Segment(GuildWarKind.Plunder, GuildWarPhase.Battle) with { Cancelled = true };
        var notOpen = Segment(GuildWarKind.Plunder, GuildWarPhase.Idle) with { NotOpen = true };
        var maintenance = Segment(GuildWarKind.Plunder, GuildWarPhase.Ready) with { Sealed = true };
        var cancelledWhileIdle = Segment(GuildWarKind.Plunder, GuildWarPhase.Idle) with { Cancelled = true };

        Assert.Equal(GuildWarStatus.PlunderKingChanged, GuildWarStatus.Of(kingChanged));
        Assert.Equal(GuildWarStatus.PlunderNotOpen, GuildWarStatus.Of(notOpen));
        Assert.Equal(GuildWarStatus.PlunderMaintenance, GuildWarStatus.Of(maintenance));
        Assert.Equal(GuildWarStatus.PlunderIdle, GuildWarStatus.Of(cancelledWhileIdle));
    }

    // Ended: protected again after the battle.
    [Theory]
    [InlineData(GuildWarPhase.Idle, 0)]
    [InlineData(GuildWarPhase.Ready, 1)]
    [InlineData(GuildWarPhase.Battle, 1)]
    [InlineData(GuildWarPhase.Ended, 0)]
    public void Dark_altar_protected_battle(GuildWarPhase phase, int status)
    {
        var segment = Segment(GuildWarKind.DarkAltar, phase);

        Assert.Equal(status, GuildWarStatus.Of(segment));
    }

    [Fact]
    public void Dark_altar_is_sealed_before_unseal_time_or_by_the_operator()
    {
        var beforeUnseal = Segment(GuildWarKind.DarkAltar, GuildWarPhase.Idle) with { NotOpen = true };
        var sealedByOperator = Segment(GuildWarKind.DarkAltar, GuildWarPhase.Battle) with { Sealed = true };

        Assert.Equal(GuildWarStatus.DarkAltarSealed, GuildWarStatus.Of(beforeUnseal));
        Assert.Equal(GuildWarStatus.DarkAltarSealed, GuildWarStatus.Of(sealedByOperator));
    }

    [Fact]
    public void Tournament_and_sabuk_rounds_are_unchanged()
    {
        Assert.Equal(5, GuildWarStatus.Of(Segment(GuildWarKind.Tournament, GuildWarPhase.Ended, 1)));
        Assert.Equal(9, GuildWarStatus.Of(Segment(GuildWarKind.Sabuk, GuildWarPhase.Ended, 3)));
        Assert.Equal(1, GuildWarStatus.Of(Segment(GuildWarKind.Sabuk, GuildWarPhase.Ready, 1)));
    }
}
