using Mistgate.Domain.Quests;
using Mistgate.Game.Guilds.Coop;
using Mistgate.GameData.Quests;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Guilds;

/// <summary>Guild cooperative mission rules that need no server: clear-count resets and event matching.</summary>
public sealed class GuildCoopMissionRuleTests
{
    private static readonly GuildCoopMissionRegistry Registry = new(TestServer.Data);

    [Fact]
    public void Clear_counts_restart_after_the_reset_that_follows_the_last_clear()
    {
        var mission = new CharacterCoopMission { ClearCount = 3, WeekClearCount = 7, ClearedAt = 1_000 };

        CoopClearCounters.Refresh(mission, lastDailyReset: 2_000, lastWeeklyReset: 500);

        Assert.Equal(0, mission.ClearCount);
        Assert.Equal(7, mission.WeekClearCount);
    }

    [GameDataFact]
    public void A_contents_mission_counts_only_its_own_detail()
    {
        var raid = Registry.Missions.FirstOrDefault(mission => mission.Type == QuestMissionType.Learn
            && mission.Target == CoopContents.Raid && mission.Detail > 0);
        if (raid is null) return;

        Assert.True(raid.Matches(new CoopMissionEvent(QuestMissionType.Learn, CoopContents.Raid, raid.Detail)));
        Assert.False(raid.Matches(new CoopMissionEvent(QuestMissionType.Learn, CoopContents.Raid, raid.Detail + 1)));
        Assert.False(raid.Matches(new CoopMissionEvent(QuestMissionType.Learn, CoopContents.Support, raid.Detail)));
    }
}
