using Mistgate.Domain.Content;
using Mistgate.Domain.Guilds;
using Microsoft.EntityFrameworkCore;
using Mistgate.Game.Guilds.Coop;
using Mistgate.Game.Guilds.DailyMissions;
using Mistgate.Game.Time;
using Mistgate.GameData.Quests;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Quest;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Guilds;

/// <summary>
/// Guild daily missions on the real tables: game events count toward the matching missions of guild members, and
/// turning in pays the member and the guild once per day.
/// </summary>
public sealed class GuildDailyMissionTests : IAsyncLifetime
{
    private const int FieldStage = 10101;

    private TestServer _server = null!;

    public async Task InitializeAsync() => _server = await TestServer.StartAsync();

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private GuildDailyMissionDef GatherMission => _server.Get<GuildDailyMissionRegistry>().Missions
        .Where(mission => mission.Type == QuestMissionType.GatheringObjectType)
        .OrderBy(mission => mission.MissionId)
        .First();

    [GameDataFact]
    public async Task A_gather_of_the_mission_type_counts_and_is_pushed()
    {
        var client = await MemberAsync();

        await GatherAsync(client, GatherMission.Target);

        var row = await RowAsync(client.CharacterId, GatherMission.MissionId);
        Assert.Equal(1, row!.Value);
        var pushed = client.Received<GAME_CLIENT_GUILD_DAILY_MISSION_DATA>(PacketType.GameClientGuildDailyMissionData);
        Assert.Contains(pushed[^1].GuildDailyMissionInfos, info => info.Index == GatherMission.MissionId && info.Count == 1);
    }

    [GameDataFact]
    public async Task A_character_without_a_guild_counts_nothing()
    {
        var characterId = await _server.CreateCharacterAsync();
        var client = _server.Connect(characterId);

        await GatherAsync(client, GatherMission.Target);

        Assert.Null(await RowAsync(characterId, GatherMission.MissionId));
    }

    [GameDataFact]
    public async Task Turning_in_a_finished_mission_pays_member_and_guild_once()
    {
        var client = await MemberAsync();
        for (var i = 0; i < GatherMission.Count; i++)
        {
            await GatherAsync(client, GatherMission.Target);
        }

        Assert.Equal(GuildDailyMissionService.StateCompletable, (await RowAsync(client.CharacterId, GatherMission.MissionId))!.Value2);

        var reply = await TurnInAsync(client);

        Assert.Equal(0, reply.Result);
        Assert.Contains(GatherMission.MissionId, reply.Indexs);
        Assert.NotEmpty(reply.CostInfos);
        Assert.True(await GuildMoneyAsync(client.CharacterId) > 0);

        var second = await TurnInAsync(client);
        Assert.Empty(second.Indexs);
    }

    private async Task<TestClient> MemberAsync()
    {
        var (characterId, _) = await GuildFixtures.MemberAsync(_server);
        var client = _server.Connect(characterId);
        await client.EnterWorldAsync(FieldStage, 0, 0);

        return client;
    }

    private Task GatherAsync(TestClient client, int gatherType)
    {
        return client.RunAsync<GuildCoopProgressService>((progress, _) =>
            progress.OnObjectGatheredAsync(client.CharacterId, gatherType));
    }

    private async Task<GAME_CLIENT_ENDQUEST_GUILD_DAILY_ALL_MISSION> TurnInAsync(TestClient client)
    {
        client.ClearSent();
        await client.SendAsync<EndquestGuildDailyAllMissionHandler>(new CLIENT_GAME_ENDQUEST_GUILD_DAILY_ALL_MISSION());

        return client.Received<GAME_CLIENT_ENDQUEST_GUILD_DAILY_ALL_MISSION>(
            PacketType.GameClientEndquestGuildDailyAllMission).Single();
    }

    private Task<ContentProgress?> RowAsync(long characterId, int missionId)
    {
        return _server.WithDbAsync(db => db.Set<ContentProgress>()
            .AsNoTracking()
            .SingleOrDefaultAsync(row => row.CharacterId == characterId
                && row.Kind == ResetService.GuildDailyKind
                && row.Key == missionId));
    }

    private Task<long> GuildMoneyAsync(long characterId)
    {
        return _server.WithDbAsync(async db =>
        {
            var guildId = await db.Set<GuildMember>()
                .Where(member => member.CharacterId == characterId)
                .Select(member => member.GuildId)
                .SingleAsync();

            return await db.Set<GuildCurrency>()
                .Where(currency => currency.GuildId == guildId)
                .SumAsync(currency => currency.Amount);
        });
    }
}
