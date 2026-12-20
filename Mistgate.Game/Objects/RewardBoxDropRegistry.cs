using System.Collections.Concurrent;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Rewards;
using Mistgate.Game.Warp;
using Mistgate.Game.World;
using Mistgate.GameData;
using Mistgate.Protocol;

namespace Mistgate.Game.Objects;

/// <summary>
/// Objects a monster leaves on the ground when it dies (the "drop reward box" action of its MONSTER_AI rows,
/// AiActionType 26 with the DROP_REWARD_BOX_TYPE_PIE group in AiActionValue_2):
///  - how many: one weighted pick among the group's rows (RewardBoxDropCount, weight RewardBoxDropChance);
///  - which: for each drop one weighted pick in DROP_REWARD_OBJECT_GROUP (ObjectID, weight Object_Drop_Chance);
///  - where: Object_Drop_Datum_Point 2 = within Object_Drop_Datum_Point_Range of the death spot, on one of the group's
///    DROP_REWARD_BOX_POSITION points in that range when it has some, else a random spot in the range; other values
///    drop at the death spot.
/// Each object is a one-use object of <see cref="WorldObjectRegistry.PlaceTimed"/> (it lasts OBJECT.ObjectLifeTime) and is
/// picked up by the ordinary gather cast.
/// </summary>
public sealed class RewardBoxDropRegistry(GameTables data, MonsterDataRegistry monsters, WorldObjectRegistry objects)
{
    private const int DropRewardBoxAction = 26;
    private const int AiActionSlots = 4;
    private const int NearDeathSpot = 2;

    private readonly ConcurrentDictionary<int, int[]> _groupsOf = new();
    private readonly ConcurrentDictionary<int, IReadOnlyList<float[]>> _positions = new();

    /// <summary>DROP_REWARD_BOX_TYPE_PIE groups the monster drops on death (none for most monsters).</summary>
    public IReadOnlyList<int> Groups(int monsterId) => _groupsOf.GetOrAdd(monsterId, LoadGroups);

    /// <summary>Roll and place the monster's death drops around <paramref name="at"/>, shown to the players in range.</summary>
    public async Task<List<WorldObject>> DropAsync(Zone zone, int monsterId, _vector3 at)
    {
        var placed = Groups(monsterId)
            .SelectMany(group => Roll(group, at))
            .Select(drop => objects.PlaceTimed(zone, drop.ObjectId, drop.Spot))
            .OfType<WorldObject>()
            .ToList();

        foreach (var worldObject in placed)
        {
            await AoiVisibility.RefreshEntityAsync(zone, worldObject);
        }

        return placed;
    }

    /// <summary>The objects (id and spot) one death drops for a pie group.</summary>
    public IEnumerable<(int ObjectId, _vector3 Spot)> Roll(int pieGroup, _vector3 at)
    {
        var pies = data.Table("DROP_REWARD_BOX_TYPE_PIE").Where("PieTypeRewardBoxGroupId", pieGroup).ToList();
        if (RewardService.Pick(pies, row => row.Long("RewardBoxDropChance")) is not { } pie)
        {
            yield break;
        }

        var choices = data.Table("DROP_REWARD_OBJECT_GROUP")
            .Where("Drop_Reward_Object_GroupID", pie.Int("DROP_REWARD_OBJECTGROUPID"))
            .ToList();
        var positionGroup = pie.Int("DropPositionGroupId");

        for (var i = 0; i < pie.Int("RewardBoxDropCount"); i++)
        {
            if (RewardService.Pick(choices, row => row.Long("Object_Drop_Chance")) is { } choice)
            {
                yield return (choice.Int("ObjectID"), Spot(choice, positionGroup, at));
            }
        }
    }

    private _vector3 Spot(CsvRow choice, int positionGroup, _vector3 at)
    {
        var range = choice.Float("Object_Drop_Datum_Point_Range");
        if (choice.Int("Object_Drop_Datum_Point") != NearDeathSpot || range <= 0)
        {
            return new _vector3 { X = at.X, Y = at.Y, Z = at.Z };
        }

        var inRange = Positions(positionGroup)
            .Where(point => Math.Pow(point[0] - at.X, 2) + Math.Pow(point[1] - at.Y, 2) <= range * range)
            .ToList();

        if (inRange.Count > 0)
        {
            var point = inRange[Random.Shared.Next(inRange.Count)];
            return new _vector3 { X = point[0], Y = point[1], Z = point[2] };
        }

        var angle = Random.Shared.NextDouble() * 2 * Math.PI;
        var distance = range * Math.Sqrt(Random.Shared.NextDouble());

        return new _vector3
        {
            X = at.X + (float)(Math.Cos(angle) * distance),
            Y = at.Y + (float)(Math.Sin(angle) * distance),
            Z = at.Z,
        };
    }

    private IReadOnlyList<float[]> Positions(int positionGroup)
    {
        return _positions.GetOrAdd(positionGroup, group => data.Table("DROP_REWARD_BOX_POSITION")
            .Where("DropPositionGroupId", group)
            .Select(row => WaypointFinder.ParseXyz(row["Position"]))
            .ToList());
    }

    private int[] LoadGroups(int monsterId)
    {
        var aiIndex = monsters.Row(monsterId)?.Int("AiIndex") ?? 0;
        if (aiIndex == 0)
        {
            return [];
        }

        return data.Table("MONSTER_AI")
            .Where("AiIndex", aiIndex)
            .SelectMany(row => Enumerable.Range(1, AiActionSlots)
                .Where(slot => row.Int($"AiActionType_{slot}") == DropRewardBoxAction)
                .Select(slot => row.Int($"AiActionValue{slot}_2")))
            .Where(group => group > 0)
            .Distinct()
            .ToArray();
    }
}
