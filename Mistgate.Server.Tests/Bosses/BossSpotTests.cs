using Mistgate.Game.Bosses;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;
using Xunit.Abstractions;

namespace Mistgate.Server.Tests.Bosses;

/// <summary>
/// Boss rows whose map has no marker named after the boss still find their place: the item links and missions that
/// send the player to the boss on its stage, else the spot of the other rows of the same map with the same spawn
/// position number, else of the same boss on that map.
/// </summary>
public sealed class BossSpotTests(ITestOutputHelper output) : IAsyncLifetime
{
    private TestServer _server = null!;

    public async Task InitializeAsync() => _server = await TestServer.StartAsync();

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private BossScheduleRegistry Schedules => _server.Get<BossScheduleRegistry>();

    private (float X, float Y, float Z) SpotOf(int timelineId)
    {
        var schedule = Schedules.All.Single(row => row.TimelineId == timelineId);
        var point = Schedules.SpawnPointOf(schedule);
        Assert.NotNull(point);

        return (point.X, point.Y, point.Z);
    }

    [GameDataTheory]
    [InlineData(50100, -880f, 6110f, -1670f)] // Leader's Chamber III 1F: item link of the boss on its stage
    [InlineData(20300, 0f, 13f, 456f)] // Black Flame Abaddon: item link of Nerkan's Specter
    [InlineData(1050805100, 7282f, -2156f, 2819f)] // Demoniac Mine Depths: the mission to defeat Transformed Hong Yeom
    public void A_boss_stands_where_the_tables_send_the_player_on_its_stage(int timelineId, float x, float y, float z)
    {
        Assert.Equal((x, y, z), SpotOf(timelineId));
    }

    [GameDataTheory]
    [InlineData(60104, 25349f, -21810f, 3386f)] // Secret Peak 1F, spawn position 35
    [InlineData(60304, 25349f, -21810f, 3386f)] // Secret Peak 2F, spawn position 35
    [InlineData(60201, -19925f, 22570f, 3420f)] // Secret Peak 1F, spawn position 36
    [InlineData(61104, 25349f, -21810f, 3386f)] // Secret Peak 6F, spawn position 35
    [InlineData(50300, -880f, 6110f, -1670f)] // Leader's Chamber III 3F, spawn position 1 of the Magic Square map
    public void A_boss_shares_the_spot_of_its_spawn_position_on_the_same_map(int timelineId, float x, float y, float z)
    {
        Assert.Equal((x, y, z), SpotOf(timelineId));
    }

    [GameDataFact]
    public void A_boss_without_a_shared_position_takes_the_spot_it_has_elsewhere_on_the_same_map()
    {
        // Novice Secret Peak: Thousand Blood Nefariox under its own position number, at its Secret Peak 1F spot
        Assert.Equal((25349f, -21810f, 3386f), SpotOf(55104));
    }

    [GameDataFact]
    public void Only_bosses_the_tables_give_no_place_for_stay_unplaced()
    {
        var unplaced = Schedules.Placed
            .Where(schedule => Schedules.SpawnPointOf(schedule) is null)
            .Select(schedule => $"{schedule.TimelineId}:{schedule.BossId}@{schedule.StageId}")
            .ToList();

        output.WriteLine(string.Join(Environment.NewLine, unplaced));

        Assert.True(unplaced.Count <= 5, $"{unplaced.Count} unplaced: {string.Join(", ", unplaced)}");
    }
}
