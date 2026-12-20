namespace Mistgate.Game.Items.Crafting;

/// <summary>
/// Outcome of <see cref="MakeService.MakeAsync"/>: error code and one result per attempt (0 fail, 1 success, 2 lucky).
/// </summary>
public sealed record MakeResult(int Result, List<int> Attempts, int Made);
