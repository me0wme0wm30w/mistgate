using Mistgate.Game.Bosses;
using Mistgate.Game.Combat.Spawning;

namespace Mistgate.Game.Guilds.Coop;

/// <summary>
/// The coop boss of one mission group (GUILD_COOP_MISSION_GROUP): the monster, the stage and spot where its summon object
/// stands (the group's WayPoint marker), the spot the boss appears on (<see cref="BossSpot"/>: the stage's boss spawn
/// point, see <see cref="CoopBossDefs"/>), and the mails with rewards for every guild member and for the member who dealt
/// the most damage.
/// </summary>
public sealed record CoopBossDef(
    int GroupId,
    int BossId,
    int StageId,
    int ObjectId,
    float X,
    float Y,
    float Z,
    float[] BossSpot,
    int GuildMailPresetId,
    IReadOnlyList<CoopMissionReward> GuildRewards,
    int MvpMailPresetId,
    IReadOnlyList<CoopMissionReward> MvpRewards)
{
    /// <summary>Where the boss appears: its spawn point, never respawning on its own.</summary>
    public MonsterSpawnPoint SpawnPoint(int stageId) =>
        new(stageId, BossId, BossSpot[0], BossSpot[1], BossSpot[2], 0, 1, ScheduledBoss.NoRespawn, "coop boss");
}
