namespace Mistgate.Game.DeadValley;

/// <summary>
/// The Great Lightning Circles each phase brings, around every outer boss room; the areas match the valley minimap's
/// damage-zone image of that phase (DEAD_VALLEY_SETTING Call_DamageZoneImage*):
///  - phase 1 (the circle "has been activated"): a small circle (1400002, 2450 radius) on the side platform between two
///    rooms and two strips (1400003) along the bridge in front of it, one each way;
///  - phase 2 (the circle "has been amplified"): a large circle (1400001, 4900 radius) over the room and a strip
///    (1400003) along the bridge from the room toward the centre.
/// The areas of a phase stay until the battle time is over, so the damage area only grows. Each phase is announced by its
/// "Transparent Monster" helper (<see cref="Helpers"/>), whose place-group action brings the phase's circles.
/// </summary>
public static class DeadValleyLightningPlan
{
    private const int LargeCircle = 1400001, SmallCircle = 1400002, Strip = 1400003;

    private const float BetweenRooms = 36;
    private const float Outward = 0, Inward = 180, AlongRing = 90;

    /// <summary>The helper MONSTER of each phase, in phase order.</summary>
    public static IReadOnlyList<int> Helpers { get; } = [1440007, 1440008];

    public static IReadOnlyList<IReadOnlyList<DeadValleyLightningSpot>> Phases { get; } =
    [
        [
            new DeadValleyLightningSpot(SmallCircle, BetweenRooms, 19_550, Outward),
            new DeadValleyLightningSpot(Strip, BetweenRooms, 15_550, AlongRing),
            new DeadValleyLightningSpot(Strip, BetweenRooms, 15_550, -AlongRing),
        ],
        [
            new DeadValleyLightningSpot(LargeCircle, 0, 19_800, Outward),
            new DeadValleyLightningSpot(Strip, 0, 15_850, Inward),
        ],
    ];
}
