using Mistgate.Game.Combat;
using Mistgate.Game.Objects;
using Mistgate.Protocol;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Objects;

/// <summary>
/// World objects on the wire: entity type 3 (DISAPPEAR entity types: 1 PC, 2 NPC/monster, 3 object, 5 totem; the client
/// ignores 4) and the object state flag the client tests with (state &amp; 0x64) == 0x64 (100 = used up, 0 = usable).
/// </summary>
public sealed class WorldObjectWireTests
{
    private static WorldObject Ore(int uses)
    {
        var row = TestServer.Data.Table("OBJECT").Rows.First();
        var definition = WorldObjectDef.From(row);
        var spawn = new ObjectSpawnPoint(1, definition.ObjectId, 0, 0, 0, 0, 60, "test");

        return new WorldObject
        {
            Uid = 7,
            ZoneUid = 1,
            Def = definition,
            Spawn = spawn,
            Position = new _vector3(),
            MaxUses = 3,
            RemainingUses = uses,
        };
    }

    [Fact]
    public void Entity_types_match_the_client_switch()
    {
        var entityTypes = (EntityTypes.User, EntityTypes.Monster, EntityTypes.Object, EntityTypes.Totem);

        Assert.Equal((1, 2, 3, 5), entityTypes);
        Assert.Equal(3, WorldObject.ObjectEntityType);
    }

    [GameDataFact]
    public void A_used_up_object_reports_state_100_and_a_usable_one_0()
    {
        Assert.Equal(0u, Ore(2).State);
        Assert.Equal(100u, Ore(0).State);
        Assert.Equal(0x64u, Ore(0).State & 0x64);
        Assert.Equal(100u, Ore(0).ToAppear(created: false).ObjectState);
    }

    [GameDataFact]
    public void Disappear_carries_entity_type_3()
    {
        var usedUp = Ore(0);

        var (packetType, message) = usedUp.DisappearPacket(0);

        Assert.Equal(PacketType.GameClientDisappearEntity, packetType);
        Assert.Equal(3, ((_packet_s_disappear_entity)message).EntityType);
    }
}
