using Mistgate.Game.GuildWars.Battlefields;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.GuildWars;

/// <summary>War objective positions from the WAYPOINT_&lt;stage&gt; map markers.</summary>
public sealed class GuildWarMarkerTests
{
    private static float[]? Marker(int stage, WaypointSubType type)
    {
        return GuildWarSpots.Marker(TestServer.Data, stage, type);
    }

    // 205 has no waypoint table of its own: it shares the map of 201.
    // 201500010 is placed by Location, not WarpCoordinate.
    [GameDataTheory]
    [InlineData(201, WaypointSubType.SabukWarCapture, 16070f, -17438f, 2102f)]
    [InlineData(205, WaypointSubType.SabukWarCapture, 16070f, -17438f, 2102f)]
    [InlineData(214, WaypointSubType.SabukWarCapture, 16070f, -17438f, 2102f)]
    [InlineData(221, WaypointSubType.SabukWarCapture, 1f, 0f, 1154f)]
    [InlineData(3010, WaypointSubType.WarBoss, 60f, -13940f, 50f)]
    [InlineData(201003013, WaypointSubType.Monolith, 2835f, 2227f, 1369f)]
    [InlineData(201003033, WaypointSubType.Monolith, 2835f, 2227f, 1369f)]
    [InlineData(201003013, WaypointSubType.AltarOfDarkness, -3735f, 8427f, 67.063f)]
    [InlineData(301011010, WaypointSubType.BlackDragonAltar, 361f, 4658f, 102f)]
    [InlineData(301011020, WaypointSubType.BlackDragonAltar, -18261f, 8349f, 407f)]
    [InlineData(201500010, WaypointSubType.BlackDragonAltar, -16781f, 1091f, 4012f)]
    public void Objective_stands_at_its_marker(int stage, WaypointSubType type, float x, float y, float z)
    {
        var position = Marker(stage, type);

        Assert.NotNull(position);
        Assert.Equal(x, position[0], 3);
        Assert.Equal(y, position[1], 3);
        Assert.Equal(z, position[2], 3);
    }

    [GameDataFact]
    public void Siege_stage_has_no_marker()
    {
        Assert.Null(Marker(101, WaypointSubType.SabukWarCapture));
        Assert.Null(Marker(101, WaypointSubType.WarBoss));
    }

    [GameDataFact]
    public void Sabuk_castle_lists_four_guardians_and_outposts()
    {
        var guardians = GuildWarSpots.Markers(TestServer.Data, 221, WaypointSubType.SabukWarBoss);
        var outposts = GuildWarSpots.Markers(TestServer.Data, 221, WaypointSubType.SabukWarOutpost);

        Assert.Equal(4, guardians.Count);
        Assert.Equal(4, outposts.Count);
    }
}
