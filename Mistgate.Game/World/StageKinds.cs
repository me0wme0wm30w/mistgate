namespace Mistgate.Game.World;

/// <summary>
/// STAGE.StageType groups. 1 = open field (Outpost, Bicheon Castle, Ginkgo Valley...), 2 = single field (story maps such as
/// Underground Valley, [Mystery] maps), 10 = base/test stages; every other type is a
/// dungeon/raid/instance-like stage (labyrinth floors, secret peak, magic square, boss rooms, sanctuaries, castle sieges...).
/// Entering one of those from the field saves the escape position; leaving returns there.
/// </summary>
public static class StageKinds
{
    public const string Field = "1";
    public const string SingleField = "2";
    public const string Base = "10";

    public static bool IsOpenWorld(string? stageType) =>
        stageType is Field or SingleField or Base or null or "" or "0";
}
