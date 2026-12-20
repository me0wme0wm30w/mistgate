using Mistgate.Game.Combat.Spawning;
using Mistgate.Protocol;

namespace Mistgate.Game.DeadValley;

/// <summary>One placed Great Lightning Circle: the monster, where it stands, the way it faces (degrees) and its attack.</summary>
public sealed record DeadValleyLightningStriker(int MonsterId, float X, float Y, float Z, float Yaw, DeadValleyLightningAttack Attack)
{
    private const string Source = "dead valley lightning";

    /// <summary>
    /// The striker as a monster standing still on its spot, driven by the lightning schedule; it takes no damage and
    /// never respawns.
    /// </summary>
    public MonsterSpawnPoint SpawnPoint(int stageId) =>
        new(stageId, MonsterId, X, Y, Z, 0, 1, MonsterSpawnPoint.NoRespawn, Source, Yaw, Inert: true, Invulnerable: true);

    /// <summary>The position is inside the area the striker hits (ground plane).</summary>
    public bool Covers(_vector3 position)
    {
        var dx = position.X - X;
        var dy = position.Y - Y;

        if (Attack.Shape == DeadValleyLightningShape.Circle)
        {
            return dx * dx + dy * dy <= Attack.Reach * Attack.Reach;
        }

        var radians = Yaw * MathF.PI / 180f;
        var ahead = dx * MathF.Cos(radians) + dy * MathF.Sin(radians);
        var aside = -dx * MathF.Sin(radians) + dy * MathF.Cos(radians);

        return ahead >= 0 && ahead <= Attack.Reach && MathF.Abs(aside) <= Attack.Width / 2;
    }
}
