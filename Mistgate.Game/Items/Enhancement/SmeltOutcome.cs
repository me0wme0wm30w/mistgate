
namespace Mistgate.Game.Items.Enhancement;

/// <summary>Result of one smelting attempt (<see cref="SmeltingService"/>).</summary>
public enum SmeltOutcome
{
    Fail = 0,
    Success = 1,
    Keep = 2,
    Down = 3,
    Break = 4,
}
