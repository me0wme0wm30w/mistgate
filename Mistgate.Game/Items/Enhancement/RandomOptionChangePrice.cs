namespace Mistgate.Game.Items.Enhancement;

/// <summary>
/// What one random option change costs (an ITEM_OPTION_GRADE row, normal or special columns) and how many option slots
/// may be locked for it (the row's ITEM_OPTION_LOCK group). <see cref="LockCostCounts"/>[n - 1] is the extra amount of
/// <see cref="LockCostId"/> for n locked slots.
/// </summary>
public sealed record RandomOptionChangePrice(
    IReadOnlyList<(int Type, long Amount)> Costs,
    IReadOnlyList<(int Id, long Count)> Materials,
    int LockCountMax,
    int LockCostId,
    IReadOnlyList<long> LockCostCounts)
{
    /// <summary>The currencies to pay for a change with <paramref name="lockCount"/> locked slots.</summary>
    public List<(int Type, long Amount)> CostsFor(int lockCount)
    {
        var costs = Costs.ToList();

        if (lockCount > 0 && lockCount <= LockCostCounts.Count)
        {
            costs.Add((LockCostId, LockCostCounts[lockCount - 1]));
        }

        return costs;
    }
}
