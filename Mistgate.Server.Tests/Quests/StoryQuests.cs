
namespace Mistgate.Server.Tests.Quests;

/// <summary>Real main-story quests from the game data, which the quest tests run on.</summary>
public static class StoryQuests
{
    /// <summary>
    /// 100002330: row 1 MoveTo (100) on stage 100004020 at (-4100, 8080) r=200; row 2 PhaseQuestComplete (84),
    /// phasing 10027.
    /// </summary>
    public const int MoveThenPhase = 100002330;

    /// <summary>The story step after <see cref="MoveThenPhase"/>.</summary>
    public const int AfterMoveThenPhase = 100002350;

    public const int Stage = 100004020;
    public const float MoveToX = -4100f;
    public const float MoveToY = 8080f;
    public const int Phasing = 10027;

    /// <summary>100000030: one TalkNPCFind (11) row, NPC 2031.</summary>
    public const int TalkToNpc = 100000030;
    public const int TalkNpcId = 2031;

    /// <summary>100000500: one KillMonster (8052) row, monster 100001066 x3.</summary>
    public const int KillThree = 100000500;
    public const int KillTarget = 100001066;
}
