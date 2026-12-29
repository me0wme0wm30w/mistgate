using Mistgate.Config;
using Mistgate.Game.Combat;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Combat;

/// <summary>SYSTEM_DATA combat constants: the real table, the operator overrides and the context pairs.</summary>
public sealed class CombatConstantsTests
{
    [GameDataFact]
    public void Loaded_from_SYSTEM_DATA()
    {
        var constants = new CombatConstantsRegistry(TestServer.Data, new ServerConfig()).Current;

        Assert.Equal(CombatConstants.Default, constants);
        Assert.Equal(950, constants.BaseAccuracy);
        Assert.Equal(3000, constants.MinAccuracy);
        Assert.Equal(35000, constants.DamageAmplifyMax);
        Assert.False(constants.MonsterKillFloor);
    }

    [GameDataFact]
    public void Operator_overrides_by_column_name()
    {
        var config = new ServerConfig
        {
            Developer = { MonsterDamageFloor = true },
            CombatConstantOverrides = { ["Base_Accuracy"] = 1000, ["Per_PvP_MaxAmplify"] = 5000 },
        };

        var constants = new CombatConstantsRegistry(TestServer.Data, config).Current;

        Assert.Equal(1000, constants.BaseAccuracy);
        Assert.Equal((-3000, 5000), constants.AmplifyRange(DamageContext.PvP));
        Assert.True(constants.MonsterKillFloor);
    }

    [Theory]
    [InlineData(DamageContext.PvP, -3000, 3000)]
    [InlineData(DamageContext.UserToMonster, -30000, 5000)]
    [InlineData(DamageContext.UserToBoss, -30000, 30000)]
    [InlineData(DamageContext.MonsterToUser, -3000, 30000)]
    [InlineData(DamageContext.BossToUser, -3000, 30000)]
    [InlineData(DamageContext.MonsterToMonster, -3000, 50000)]
    [InlineData(DamageContext.MonsterToBoss, -3000, 50000)]
    public void Context_amplify_pairs(DamageContext context, int min, int max)
    {
        Assert.Equal((min, max), CombatConstants.Default.AmplifyRange(context));
    }
}
