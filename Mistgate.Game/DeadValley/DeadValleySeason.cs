namespace Mistgate.Game.DeadValley;

/// <summary>One Dead Valley season: its id and its first and last second (unix seconds, both included).</summary>
public sealed record DeadValleySeason(int Id, long Start, long End);
