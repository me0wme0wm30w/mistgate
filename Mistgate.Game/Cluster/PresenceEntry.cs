namespace Mistgate.Game.Cluster;

/// <summary>
/// An online character as the whole cluster sees it (store key ClusterKeys.Presence): the node and session it plays on,
/// its home world, the world it plays on (expedition / Domination), and what the friend list shows (stage, level).
/// </summary>
public sealed record PresenceEntry(
    long CharacterId,
    long AccountId,
    string NodeId,
    long SessionId,
    int WorldId,
    int PlayWorldId,
    int StageId,
    int Level,
    int ClassId,
    string Name);
