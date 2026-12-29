using Xunit;

namespace Mistgate.Server.Tests.Infrastructure;

/// <summary>A theory that reads the real game data: skipped (with the reason) when it is not present (<see cref="TestGameData"/>).</summary>
public sealed class GameDataTheoryAttribute : TheoryAttribute
{
    public GameDataTheoryAttribute()
    {
        Skip = TestGameData.SkipReason;
    }
}
