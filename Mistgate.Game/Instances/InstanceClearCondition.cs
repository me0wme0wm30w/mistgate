namespace Mistgate.Game.Instances;

/// <summary>What clears an instance.</summary>
public enum InstanceClearCondition
{
    /// <summary>Never cleared (timed stay only: the time limit ends it).</summary>
    None = 0,

    /// <summary>Every INSTANCE_DUNGEON_INFO.DungeonBossMonsterId monster of the instance is dead.</summary>
    BossKill = 1,

    /// <summary>Every monster of the instance is dead (dungeons without a known boss).</summary>
    AllMonsters = 2,
}
