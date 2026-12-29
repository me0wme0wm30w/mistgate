using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Guilds;
using Mistgate.Domain.Quests;
using Mistgate.Game;
using Mistgate.Game.Guilds;
using Mistgate.Game.Guilds.Coop;
using Mistgate.GameData.Quests;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Quest;
using Mistgate.Server.Handlers.World.Guild;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Guilds;

/// <summary>
/// Guild cooperative missions on the real tables: the guild board opened by the coop development level, taking a
/// mission, counting game events toward it, turning it in for member rewards and guild coop points, the mission
/// group completing, and the per-member limits.
/// </summary>
public sealed class GuildCoopMissionTests : IAsyncLifetime
{
    private const int FieldStage = 10101;

    private TestServer _server = null!;

    public async Task InitializeAsync() => _server = await TestServer.StartAsync();

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private GuildCoopMissionRegistry Registry => _server.Get<GuildCoopMissionRegistry>();

    [GameDataFact]
    public async Task A_guild_below_the_coop_development_level_has_no_missions()
    {
        var (client, _) = await GuildMemberAsync(developLevel: Registry.DevelopLevel - 1);

        await client.SendAsync<GuildCoopMissionListHandler>(new CLIENT_WORLD_GUILD_COOP_MISSION_LIST());

        var list = client.Received<WORLD_CLIENT_GUILD_COOP_MISSION_LIST>(PacketType.WorldClientGuildCoopMissionList);
        Assert.Equal(0, list.Single().CurrentGroupIdx);
        Assert.Empty(list.Single().CurrnetGuildMissionList);
    }

    [GameDataFact]
    public async Task An_open_guild_gets_a_group_and_a_board_of_that_group_sized_by_difficulty()
    {
        var (client, guildId) = await GuildMemberAsync();

        await client.SendAsync<GuildCoopMissionListHandler>(new CLIENT_WORLD_GUILD_COOP_MISSION_LIST());

        var list = client.Received<WORLD_CLIENT_GUILD_COOP_MISSION_LIST>(PacketType.WorldClientGuildCoopMissionList)
            .Single();
        var group = Registry.Group(list.CurrentGroupIdx);
        Assert.NotNull(group);
        Assert.Equal((ulong)guildId, list.GuildUid);

        var board = list.CurrnetGuildMissionList.Select(entry => Registry.Mission(entry.MissionIdx)!).ToList();
        Assert.All(board, mission => Assert.Equal(group.GroupId, mission.GroupId));
        for (var i = 0; i < group.BoardSizes.Count; i++)
        {
            var difficulty = CoopMissionGroupDef.DifficultyAt(i);
            Assert.Equal(group.BoardSizes[i], board.Count(mission => mission.Difficulty == difficulty));
        }
    }

    [GameDataFact]
    public async Task Taking_a_board_mission_tells_the_client_and_opens_it()
    {
        var (client, guildId) = await GuildMemberAsync();
        var mission = await PutOnBoardAsync(guildId, QuestMissionType.GatheringObjectTypeNoShare);

        await AcceptAsync(client, mission.MissionId);

        var added = client.Received<GAME_CLIENT_ADD_QUEST_COOPERATION>(PacketType.GameClientAddQuestCooperation);
        Assert.Equal(mission.MissionId, added.Single().QuestIndex);
        Assert.Equal(QuestState.InProgress, (await RowAsync(client.CharacterId, mission.MissionId))!.State);
    }

    [GameDataFact]
    public async Task A_mission_that_is_not_on_the_board_is_refused()
    {
        var (client, guildId) = await GuildMemberAsync();
        var state = await StateAsync(client);
        var board = GuildCoopMissionService.Board(state!);
        var offBoard = Registry.Missions.First(mission => mission.GroupId == state!.GroupId
            && !board.Contains(mission.MissionId));

        var refusal = await AcceptResultAsync(client, offBoard.MissionId);

        Assert.Equal(PacketError.NotMatchGuildCoopMissionId, refusal);
        Assert.Null(await RowAsync(client.CharacterId, offBoard.MissionId));
        Assert.NotEqual(0, guildId);
    }

    [GameDataFact]
    public async Task A_member_who_just_joined_waits_before_taking_missions()
    {
        var (client, guildId) = await GuildMemberAsync(joinedHoursAgo: 0);
        var mission = await PutOnBoardAsync(guildId, QuestMissionType.GatheringObjectTypeNoShare);

        var refusal = await AcceptResultAsync(client, mission.MissionId);

        Assert.Equal(PacketError.GuildCoopMissionMemberJoinTimeLimit, refusal);
    }

    [GameDataFact]
    public async Task A_member_holds_only_as_many_missions_as_the_accept_limit()
    {
        var (client, guildId) = await GuildMemberAsync();
        var first = await PutOnBoardAsync(guildId, QuestMissionType.GatheringObjectTypeNoShare);
        var board = GuildCoopMissionService.Board((await StateAsync(client))!);
        var second = board.First(missionId => missionId != first.MissionId);

        await AcceptAsync(client, first.MissionId);
        var refusal = await AcceptResultAsync(client, second);

        Assert.Equal(1, Registry.AcceptLimit);
        Assert.Equal(PacketError.NotMatchGuildCoopMissionId, refusal);
    }

    [GameDataFact]
    public async Task Gathering_the_mission_object_type_counts_and_other_types_do_not()
    {
        var (client, guildId) = await GuildMemberAsync();
        var mission = await PutOnBoardAsync(guildId, QuestMissionType.GatheringObjectTypeNoShare);
        await AcceptAsync(client, mission.MissionId);

        await client.RunAsync<GuildCoopProgressService>((coop, _) =>
            coop.OnObjectGatheredAsync(client.CharacterId, mission.Target + 1000));
        await client.RunAsync<GuildCoopProgressService>((coop, _) =>
            coop.OnObjectGatheredAsync(client.CharacterId, mission.Target));

        Assert.Equal(1, (await RowAsync(client.CharacterId, mission.MissionId))!.Count);
        var counter = client.Received<_packet_s_change_quest_counter>(PacketType.GameClientChangeQuestCounter);
        Assert.Equal(1, counter.Single().Count);
    }

    [GameDataFact]
    public async Task The_last_count_makes_the_mission_ready_to_turn_in()
    {
        var (client, guildId) = await GuildMemberAsync();
        var mission = await PutOnBoardAsync(guildId, QuestMissionType.GatheringObjectTypeNoShare);
        await AcceptAsync(client, mission.MissionId);
        await SetCountAsync(client.CharacterId, mission.MissionId, mission.Count - 1, QuestState.InProgress);

        await client.RunAsync<GuildCoopProgressService>((coop, _) =>
            coop.OnObjectGatheredAsync(client.CharacterId, mission.Target));

        Assert.Equal(QuestState.Completable, (await RowAsync(client.CharacterId, mission.MissionId))!.State);
        Assert.Single(client.Received<_packet_s_completeQuest>(PacketType.GameClientCompleteQuest));
    }

    [GameDataFact]
    public async Task A_member_who_left_the_guild_loses_the_mission_on_the_next_count()
    {
        var (client, guildId) = await GuildMemberAsync();
        var mission = await PutOnBoardAsync(guildId, QuestMissionType.GatheringObjectTypeNoShare);
        await AcceptAsync(client, mission.MissionId);
        await _server.WithDbAsync(db => db.Set<GuildMember>()
            .Where(member => member.CharacterId == client.CharacterId)
            .ExecuteDeleteAsync());

        await client.RunAsync<GuildCoopProgressService>((coop, _) =>
            coop.OnObjectGatheredAsync(client.CharacterId, mission.Target));

        var row = await RowAsync(client.CharacterId, mission.MissionId);
        Assert.Equal(QuestState.None, row!.State);
        Assert.Equal(0, row.Count);
    }

    [GameDataFact]
    public async Task Turning_in_pays_the_member_and_brings_coop_points_to_the_guild()
    {
        var (client, guildId) = await GuildMemberAsync();
        var mission = await PutOnBoardAsync(guildId, QuestMissionType.GatheringObjectTypeNoShare);
        await AcceptAsync(client, mission.MissionId);
        await SetCountAsync(client.CharacterId, mission.MissionId, mission.Count, QuestState.Completable);

        var reply = await TurnInAsync(client, mission.MissionId);

        Assert.Equal(0, reply.Result);
        Assert.Equal(1, reply.Clearcnt);
        Assert.Equal((int)mission.CoopPoint, reply.GuildPoint);
        Assert.NotEmpty(reply.CostInfos.Concat<object>(reply.RewardItem));

        var state = await StateAsync(client);
        Assert.Equal(mission.CoopPoint, state!.Point);
        Assert.DoesNotContain(mission.MissionId, GuildCoopMissionService.Board(state));
        Assert.Equal(QuestState.Completed, (await RowAsync(client.CharacterId, mission.MissionId))!.State);

        var popup = await PopupAsync(client);
        Assert.Equal((ulong)mission.CoopPoint, popup.GuildMemberList.Single().MissionPoint);
    }

    [GameDataFact]
    public async Task An_unfinished_mission_cannot_be_turned_in()
    {
        var (client, guildId) = await GuildMemberAsync();
        var mission = await PutOnBoardAsync(guildId, QuestMissionType.GatheringObjectTypeNoShare);
        await AcceptAsync(client, mission.MissionId);

        var reply = await TurnInAsync(client, mission.MissionId);

        Assert.Equal((int)PacketError.QuestdailyNotClear, reply.Result);
        Assert.Equal(0, (await StateAsync(client))!.Point);
    }

    [GameDataFact]
    public async Task Reaching_the_group_points_completes_the_group_and_starts_a_new_period()
    {
        var (client, guildId) = await GuildMemberAsync();
        var mission = await PutOnBoardAsync(guildId, QuestMissionType.GatheringObjectTypeNoShare);
        var group = Registry.Group(mission.GroupId)!;
        await _server.WithDbAsync(db => db.Set<GuildCoopMission>()
            .Where(state => state.GuildId == guildId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(state => state.Point, group.NeedPoint - 1)));
        await AcceptAsync(client, mission.MissionId);
        await SetCountAsync(client.CharacterId, mission.MissionId, mission.Count, QuestState.Completable);

        await TurnInAsync(client, mission.MissionId);

        var list = await ListAsync(client);
        Assert.Equal(0UL, list.CurrentMissionPoint);
        var cleared = list.CompleteGuildMissionGroupList.Single();
        Assert.Equal(group.GroupId, cleared.GroupIdx);
        Assert.Equal(1, cleared.SummonCount);
        Assert.NotEmpty(list.CurrnetGuildMissionList);
        Assert.Equal(0UL, (await PopupAsync(client)).GuildMemberList.Single().MissionPoint);
        Assert.NotEmpty(client.Received<WORLD_CLIENT_GUILD_COOP_MISSION_CHANGED_MISSION>(
            PacketType.WorldClientGuildCoopMissionChangedMission));
    }

    [GameDataFact]
    public async Task The_daily_clear_limit_refuses_more_missions_until_the_daily_reset()
    {
        var (client, guildId) = await GuildMemberAsync();
        var mission = await PutOnBoardAsync(guildId, QuestMissionType.GatheringObjectTypeNoShare);
        var other = Registry.Missions.First(candidate => candidate.MissionId != mission.MissionId);
        await _server.WithDbAsync(db =>
        {
            db.Set<CharacterCoopMission>().Add(new CharacterCoopMission
            {
                CharacterId = client.CharacterId,
                MissionId = other.MissionId,
                GuildId = guildId,
                State = QuestState.Completed,
                ClearCount = Registry.DailyClearLimit,
                ClearedAt = UnixTime.Now,
            });

            return db.SaveChangesAsync();
        });

        var refusal = await AcceptResultAsync(client, mission.MissionId);

        Assert.Equal(PacketError.GuildCoopMissionAllClearCount, refusal);
    }

    private async Task<(TestClient Client, long GuildId)> GuildMemberAsync(int? developLevel = null, int joinedHoursAgo = 48)
    {
        var characterId = await _server.CreateCharacterAsync(level: 60);
        var level = developLevel ?? Registry.DevelopLevel;

        var guildId = await _server.WithDbAsync(async db =>
        {
            var guild = new Guild { Name = $"G{Random.Shared.Next(100000)}", MasterId = characterId };
            db.Set<Guild>().Add(guild);
            await db.SaveChangesAsync();

            db.Set<GuildMember>().Add(new GuildMember
            {
                CharacterId = characterId,
                GuildId = guild.Id,
                Grade = GuildService.GradeMaster,
                JoinedAt = DateTime.UtcNow.AddHours(-joinedHoursAgo),
            });
            db.Set<GuildDevelop>().Add(new GuildDevelop { GuildId = guild.Id, DevId = Registry.DevelopId, Level = level });
            await db.SaveChangesAsync();

            return guild.Id;
        });

        // Online in a field, so pushes reach this connection.
        var client = _server.Connect(characterId);
        await client.EnterWorldAsync(FieldStage, 0, 0);

        return (client, guildId);
    }

    /// <summary>Start the guild's period and put a mission of <paramref name="type"/> from its group on the board.</summary>
    private async Task<CoopMissionDef> PutOnBoardAsync(long guildId, QuestMissionType type)
    {
        var state = (await StartAsync(guildId))!;
        var mission = Registry.Missions.First(candidate => candidate.GroupId == state.GroupId && candidate.Type == type);

        var board = GuildCoopMissionService.Board(state)
            .Where(missionId => missionId != mission.MissionId)
            .Prepend(mission.MissionId);
        var missionIds = string.Join(',', board);
        await _server.WithDbAsync(db => db.Set<GuildCoopMission>()
            .Where(row => row.GuildId == guildId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(row => row.MissionIds, missionIds)));

        return mission;
    }

    private async Task<GuildCoopMission?> StartAsync(long guildId)
    {
        GuildCoopMission? state = null;
        var client = _server.Connect(0);
        await client.RunAsync<GuildCoopMissionService>(async (coop, _) => state = await coop.StateAsync(guildId));

        return state;
    }

    private async Task<GuildCoopMission?> StateAsync(TestClient client)
    {
        var guildId = await _server.WithDbAsync(db => db.Set<GuildMember>()
            .Where(member => member.CharacterId == client.CharacterId)
            .Select(member => member.GuildId)
            .FirstOrDefaultAsync());

        return await StartAsync(guildId);
    }

    private Task<CharacterCoopMission?> RowAsync(long characterId, int missionId)
    {
        return _server.WithDbAsync(db => db.Set<CharacterCoopMission>()
            .AsNoTracking()
            .SingleOrDefaultAsync(row => row.CharacterId == characterId && row.MissionId == missionId));
    }

    private Task SetCountAsync(long characterId, int missionId, int count, QuestState state)
    {
        return _server.WithDbAsync(db => db.Set<CharacterCoopMission>()
            .Where(row => row.CharacterId == characterId && row.MissionId == missionId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(row => row.Count, count)
                .SetProperty(row => row.State, state)));
    }

    private Task AcceptAsync(TestClient client, int missionId)
    {
        var request = new CLIENT_GAME_ACCEPT_SUBQUEST { QuestIndex = missionId };

        return client.SendAsync<AcceptSubquestHandler>(request);
    }

    private async Task<PacketError?> AcceptResultAsync(TestClient client, int missionId)
    {
        PacketError? refusal = null;
        await client.RunAsync<GuildCoopQuestService>(async (coop, _) =>
            refusal = await coop.AcceptAsync(client.CharacterId, missionId, 0));

        return refusal;
    }

    private async Task<GAME_CLIENT_ENDQUEST_COOPERATION> TurnInAsync(TestClient client, int missionId)
    {
        client.ClearSent();
        await client.SendAsync<CommitSubquestHandler>(new CLIENT_GAME_COMMIT_SUBQUEST { QuestIndex = missionId });

        return client.Received<GAME_CLIENT_ENDQUEST_COOPERATION>(PacketType.GameClientEndquestCooperation).Single();
    }

    private async Task<WORLD_CLIENT_GUILD_COOP_MISSION_LIST> ListAsync(TestClient client)
    {
        await client.SendAsync<GuildCoopMissionListHandler>(new CLIENT_WORLD_GUILD_COOP_MISSION_LIST());

        return client.Received<WORLD_CLIENT_GUILD_COOP_MISSION_LIST>(PacketType.WorldClientGuildCoopMissionList)[^1];
    }

    private async Task<WORLD_CLIENT_GUILD_COOP_MISSION_MEMBER_POPUP> PopupAsync(TestClient client)
    {
        var request = new CLIENT_WORLD_GUILD_COOP_MISSION_MEMBER_POPUP();
        await client.SendAsync<GuildCoopMissionMemberPopupHandler>(request);

        return client.Received<WORLD_CLIENT_GUILD_COOP_MISSION_MEMBER_POPUP>(
            PacketType.WorldClientGuildCoopMissionMemberPopup)[^1];
    }
}
