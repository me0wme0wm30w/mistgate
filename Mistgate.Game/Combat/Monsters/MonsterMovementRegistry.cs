using Mistgate.Game.Navigation;
using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.Combat.Monsters;

/// <summary>Monster locomotion over the navmesh: path following and guarded straight moves.</summary>
public sealed class MonsterMovementRegistry(NavigationRegistry navigation)
{
    /// <summary>
    /// Walk up to <paramref name="step"/> along the navmesh path to <paramref name="to"/> (stopping <paramref name="stopAt"/>
    /// short of it). Returns false when the destination is unreachable; without terrain this is a straight move.
    /// </summary>
    public bool MoveAlongPath(Zone zone, MonsterEntity monster, _vector3 to, float step, float stopAt)
    {
        var navMesh = navigation.Current;
        var straight = !navMesh.HasTerrain(zone.StageId)
                       || PlanarMath.Dist(monster.Position, to) <= stopAt + 1
                       || navMesh.Raycast(zone.StageId, monster.Position, to);

        if (straight)
        {
            MoveTowards(zone, monster, to, step, stopAt, guard: false);
            return true;
        }

        if (navMesh.FindPath(zone.StageId, monster.Position, to) is not { Count: > 0 } path)
        {
            return false;
        }

        var budget = Math.Min(step, Math.Max(0, PlanarMath.Dist(monster.Position, to) - stopAt));

        foreach (var corner in path)
        {
            if (budget <= 0)
            {
                break;
            }

            var distance = PlanarMath.Dist(monster.Position, corner);
            if (distance <= budget)
            {
                monster.Position = new _vector3 { X = corner.X, Y = corner.Y, Z = corner.Z };
                budget -= distance;
                continue;
            }

            MoveTowards(zone, monster, corner, budget, 0, guard: false);
            break;
        }

        return true;
    }

    /// <summary>Straight move; with <paramref name="guard"/> it refuses to step through walls / off the navmesh.</summary>
    public void MoveTowards(Zone zone, MonsterEntity monster, _vector3 to, float step, float stopAt, bool guard = true)
    {
        var distance = PlanarMath.Dist(monster.Position, to);
        var travel = Math.Min(step, Math.Max(0, distance - stopAt));
        if (distance < 1 || travel <= 0)
        {
            return;
        }

        var fraction = travel / distance;
        var next = new _vector3
        {
            X = monster.Position.X + (to.X - monster.Position.X) * fraction,
            Y = monster.Position.Y + (to.Y - monster.Position.Y) * fraction,
            Z = monster.Position.Z,
        };

        if (guard && !navigation.Current.Raycast(zone.StageId, monster.Position, next))
        {
            return;
        }

        if (navigation.Current.GroundZ(zone.StageId, next.X, next.Y, next.Z) is { } groundZ)
        {
            next.Z = groundZ;
        }

        monster.Position = next;
    }

    /// <summary>Clear line between two points on the stage's navmesh.</summary>
    public bool Raycast(int stageId, _vector3 from, _vector3 to) => navigation.Current.Raycast(stageId, from, to);
}
