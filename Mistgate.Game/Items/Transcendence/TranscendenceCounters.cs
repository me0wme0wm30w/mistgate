using Mistgate.Game.Achievements;

namespace Mistgate.Game.Items.Transcendence;

/// <summary>
/// The play-data events one paid special enhancement attempt counts by item kind: magic stones and spirit treasures
/// have attempt / success / failure counters, mystical pieces none.
/// </summary>
public static class TranscendenceCounters
{
    public static PlayDataEvent[] Events(TranscendenceTarget target, TranscendenceResult roll)
    {
        var succeeded = roll == TranscendenceResult.Success;

        return target switch
        {
            TranscendenceTarget.MagicStone => PlayDataEvents.MagicStoneTranscended(succeeded),
            TranscendenceTarget.SpiritTreasure => PlayDataEvents.SpiritTreasureTranscended(succeeded),
            _ => [],
        };
    }
}
