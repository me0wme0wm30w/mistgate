namespace Mistgate.Game.Guilds.Coop;

/// <summary>
/// One GUILD_COOP_MISSION_GROUP row: how many missions of each difficulty the board offers (easy / normal / hard) and
/// the coop points that complete the group.
/// </summary>
public sealed record CoopMissionGroupDef(int GroupId, IReadOnlyList<int> BoardSizes, long NeedPoint, int CoopBossId)
{
    /// <summary>Mission difficulty of board slot list <paramref name="index"/> (1 easy, 2 normal, 3 hard).</summary>
    public static int DifficultyAt(int index) => index + 1;
}
