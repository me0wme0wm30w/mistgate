using Xunit;

namespace Mistgate.Server.Tests.Infrastructure;

/// <summary>A fact that reads the real game data: skipped (with the reason) when it is not present (<see cref="TestGameData"/>).</summary>
public sealed class GameDataFactAttribute : FactAttribute
{
    public GameDataFactAttribute()
    {
        Skip = TestGameData.SkipReason;
    }
}
