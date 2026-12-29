using Mistgate.Game.Instances;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Combat;

/// <summary>INSTANCE_DUNGEON_SETTING.BossAppearPlayer1WarpXYZ as the boss arena anchor.</summary>
public sealed class InstanceArenaTests
{
    [GameDataFact]
    public void Boss_arena_comes_from_the_cutscene_warp_spot()
    {
        var arena = InstanceSpawnGenerator.BossArena(TestServer.Data, 200400201);

        Assert.NotNull(arena);
        Assert.Equal([-15700f, 810f, 20f], arena!.Value.Player1);
        Assert.Equal((-14700f, 810f), InstanceSpawnGenerator.ArenaBossSpot(arena.Value.Player1, arena.Value.Yaw));
    }

    [GameDataFact]
    public void Stages_without_a_warp_spot_have_no_arena()
    {
        Assert.Null(InstanceSpawnGenerator.BossArena(TestServer.Data, 200300000));
    }

    [Fact]
    public void Boss_spot_follows_the_warp_direction()
    {
        var (x, y) = InstanceSpawnGenerator.ArenaBossSpot([0, 0, 0], 90);

        Assert.Equal(0, x, 3);
        Assert.Equal(InstanceSpawnGenerator.ArenaBossOffset, y, 3);
    }
}
