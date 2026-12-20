namespace Mistgate.Game.DeadValley;

/// <summary>
/// Where one Great Lightning Circle of a phase stands, repeated for every outer boss room of the valley:
/// <paramref name="Bearing"/> degrees from the direction of the room (0 = toward the room, 36 = halfway to the next one),
/// <paramref name="Distance"/> from the valley centre, and <paramref name="Facing"/> degrees added to that bearing for
/// the way it faces (0 = outward, 180 = toward the centre, 90 / -90 = along the ring).
/// </summary>
public sealed record DeadValleyLightningSpot(int MonsterId, float Bearing, float Distance, float Facing);
