using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Skill;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Stats;

/// <summary>Learning a skill adds its combat point and passives: the stats follow the reply (CHANGE_STAT).</summary>
public sealed class LearnSkillStatTests : IAsyncLifetime
{
    private const int Warrior = 1;

    /// <summary>A Warrior skill learned at level 1 without a book.</summary>
    private const int FreeSkill = 1102;

    private TestServer _server = null!;
    private TestClient _client = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _client = _server.Connect(await _server.CreateCharacterAsync(Warrior, level: 10));
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    [GameDataFact]
    public async Task Learning_a_skill_sends_the_new_stats()
    {
        await _client.SendAsync<LearnSkillHandler>(new _packet_c_learnSkill { Skillindex = FreeSkill });

        Assert.Single(_client.Received<_packet_s_learnSkill>(PacketType.GameClientLearnSkill));
        Assert.Single(_client.Received<GAME_CLIENT_CHANGE_STAT>(PacketType.GameClientChangeStat));
    }
}
