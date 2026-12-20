namespace Mistgate.Domain.Unsealing;

/// <summary>A sealed item being unsealed in one of the character's unsealing slots (unsealing_data).</summary>
public sealed class UnsealingSlot
{
    public long CharacterId { get; set; }
    public int Slot { get; set; }
    public int ItemIndex { get; set; }

    /// <summary>Unix seconds the unsealing started.</summary>
    public long StartTime { get; set; }

    /// <summary>Total unsealing duration in seconds (ITEM_UNSEALING.UnsealingTime).</summary>
    public int Duration { get; set; }

    /// <summary>Seconds removed by acceleration and support.</summary>
    public int AccelerateSeconds { get; set; }

    public int SupportCount { get; set; }
    public bool IsSupportable { get; set; }
}
