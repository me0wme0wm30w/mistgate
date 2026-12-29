using Mistgate.Game.Guilds.Coop;
using Mistgate.Game.Objects;
using Mistgate.Game.World;
using Mistgate.Protocol;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Objects;

/// <summary>A zone's gather objects spawn on its first player even when something was placed in it before.</summary>
public sealed class WorldObjectSpawnTests : IAsyncLifetime
{
    private TestServer _server = null!;

    public async Task InitializeAsync() => _server = await TestServer.StartAsync();

    public async Task DisposeAsync() => await _server.DisposeAsync();

    [GameDataFact]
    public void A_placed_object_does_not_keep_the_zone_objects_from_spawning()
    {
        var objects = _server.Get<WorldObjectRegistry>();
        var boss = _server.Get<GuildCoopMissionRegistry>().Bosses.OrderBy(boss => boss.GroupId).First();
        var zone = new Zone(88_501, boss.StageId);

        Assert.NotNull(objects.PlaceTimed(zone, boss.ObjectId, new _vector3 { X = 1, Y = 2, Z = 3 }));

        objects.EnsureSpawned(zone);

        var standing = zone.Objects.Values.OfType<WorldObject>().ToList();
        Assert.Contains(standing, worldObject => !worldObject.Placed && worldObject.Def.ObjectId == boss.ObjectId);
    }
}
