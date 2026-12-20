namespace Mistgate.Game.WorldServers;

/// <summary>A time window in unix seconds (expedition opening, Domination server round). <see cref="Id"/> = round number of the day (1-based).</summary>
public readonly record struct TravelWindow(long Start, long End, int Id = 1)
{
    public bool Contains(long time) => time >= Start && time < End;

    public long Left(long time) => Math.Max(0, End - time);
}
