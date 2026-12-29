using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Quest;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Quests;

/// <summary>
/// Quest requests that cannot be served are refused with notice codes the player sees as a message: abandoning a quest
/// that is not in progress, handing in one that is not done, and claiming a bonus that does not exist.
/// </summary>
public sealed class QuestRefusalTests : IAsyncLifetime
{
    private const int UnknownQuest = 987654321;

    private TestServer _server = null!;
    private TestClient _client = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _client = _server.Connect(await _server.CreateCharacterAsync(level: 30));
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    [GameDataFact]
    public async Task Abandoning_a_quest_that_is_not_in_progress_answers_quest_not_in_progress()
    {
        await _client.SendAsync<CancelSubquestHandler>(new CLIENT_GAME_CANCEL_SUBQUEST { QuestIndex = UnknownQuest });

        var reply = Assert.Single(_client.Received<GAME_CLIENT_CANCEL_SUBQUEST>(PacketType.GameClientCancelSubquest));
        Assert.Equal((int)PacketError.WarpNotDoingQuest, reply.Result);
        ErrorClasses.AssertNotice(reply.Result);
    }

    [GameDataFact]
    public async Task Handing_in_a_side_quest_that_is_not_done_answers_not_completed_yet()
    {
        await _client.SendAsync<CommitSubquestHandler>(new CLIENT_GAME_COMMIT_SUBQUEST { QuestIndex = UnknownQuest });

        var reply = Assert.Single(_client.Received<GAME_CLIENT_COMMIT_SUBQUEST>(PacketType.GameClientCommitSubquest));
        Assert.Equal((int)PacketError.QuestdailyNotClear, reply.Result);
        ErrorClasses.AssertNotice(reply.Result);
    }

    [GameDataFact]
    public async Task A_daily_homework_bonus_without_a_row_answers_no_additional_reward()
    {
        await _client.SendAsync<RewardDailyhomeworkPlusrewardHandler>(
            new CLIENT_GAME_REWARD_DAILYHOMEWORK_PLUSREWARD { Count = 9999 });

        var reply = Assert.Single(_client.Received<GAME_CLIENT_REWARD_DAILYHOMEWORK_PLUSREWARD>(
            PacketType.GameClientRewardDailyhomeworkPlusreward));
        Assert.Equal((int)PacketError.QuestdailyNotPlusReward, reply.Result);
        ErrorClasses.AssertNotice(reply.Result);
    }

    [GameDataFact]
    public async Task An_unknown_episode_reward_answers_quest_not_in_progress()
    {
        await _client.SendAsync<EndquestRelationPlusrewardHandler>(
            new CLIENT_GAME_ENDQUEST_RELATION_PLUSREWARD { RewardIndex = UnknownQuest });

        var reply = Assert.Single(_client.Received<GAME_CLIENT_ENDQUEST_RELATION_PLUSREWARD>(
            PacketType.GameClientEndquestRelationPlusreward));
        Assert.Equal((int)PacketError.WarpNotDoingQuest, reply.Result);
        ErrorClasses.AssertNotice(reply.Result);
    }
}
