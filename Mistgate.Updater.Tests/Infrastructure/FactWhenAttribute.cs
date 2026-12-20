using Xunit;

namespace Mistgate.Updater.Tests.Infrastructure;

/// <summary>A fact that needs real data: skipped (with the reason) when any of <paramref name="assets"/> is missing.</summary>
public sealed class FactWhenAttribute : FactAttribute
{
    public FactWhenAttribute(params TestAsset[] assets)
    {
        var missing = assets.Where(asset => !TestData.IsPresent(asset)).ToList();

        if (missing.Count > 0)
        {
            Skip = "test data not present: " + string.Join(", ", missing);
        }
    }
}
