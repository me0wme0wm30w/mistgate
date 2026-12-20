namespace Mistgate.GameData.Quests;

/// <summary>Who drives a quest step's progress.</summary>
public enum MissionKind
{
    /// <summary>
    /// Script/cinematic/talk/move steps: the client reports them done (quest action, cinematic end, NPC talk...).
    /// </summary>
    ClientDriven,

    /// <summary>
    /// Kill/collect steps: the server counts (combat/drops). Until combat exists these also accept client progress.
    /// </summary>
    ServerCounted,
}
