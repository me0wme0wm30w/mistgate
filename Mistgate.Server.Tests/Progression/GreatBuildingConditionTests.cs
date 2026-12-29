using Mistgate.Domain.Achievements;
using Mistgate.Domain.Buildings;
using Mistgate.Domain.Quests;
using Mistgate.Game.Items;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.GreatBuilding;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Progression;

/// <summary>
/// Great building open and step conditions against the real GREAT_BUILDING / GREAT_BUILDING_STEP tables: building
/// 1000000 opens after quest 102007700, building 6000000 after building 1000000 reached step 1, and step 2 of building
/// 1000000 needs building 6000000 at step 1; building 2000000 needs level 30 and achievement 98002001.
/// </summary>
public sealed class GreatBuildingConditionTests : IAsyncLifetime
{
    private const int QuestGatedBuilding = 1000000;
    private const int OpeningQuest = 102007700;
    private const int BuildingGatedBuilding = 6000000;
    private const int AchievementGatedBuilding = 2000000;
    private const int OpeningAchievement = 98002001;
    private const int GoldMoneyId = 2;
    private const long Step2Gold = 20000;

    private TestServer _server = null!;

    public async Task InitializeAsync() => _server = await TestServer.StartAsync();

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private static async Task<uint> OpenAsync(TestClient client, int buildingId)
    {
        client.ClearSent();
        await client.SendAsync<OpenBuildingHandler>(new CLIENT_GAME_OPEN_BUILDING { BuildingUid = (uint)buildingId });

        return Assert.Single(client.Received<GAME_CLIENT_OPEN_BUILDING>(PacketType.GameClientOpenBuilding)).Result;
    }

    private static async Task<uint> UpgradeAsync(TestClient client, int buildingId)
    {
        client.ClearSent();
        await client.SendAsync<UpgradeBuildingRequestHandler>(
            new CLIENT_GAME_UPGRADE_BUILDING_REQUEST { BuildingUid = (uint)buildingId });

        var reply = client.Received<GAME_CLIENT_UPGRADE_BUILDING_REQUEST>(PacketType.GameClientUpgradeBuildingRequest);

        return Assert.Single(reply).Result;
    }

    private Task SetBuildingAsync(long characterId, int buildingId, int level)
    {
        return _server.WithDbAsync(async db =>
        {
            db.Set<GreatBuilding>().Add(new GreatBuilding
            {
                CharacterId = characterId,
                BuildingUid = buildingId,
                Opened = true,
                Level = level,
            });
            await db.SaveChangesAsync();
        });
    }

    [GameDataFact]
    public async Task A_building_gated_by_a_quest_opens_only_once_the_quest_is_completed()
    {
        var client = _server.Connect(await _server.CreateCharacterAsync(level: 40));

        Assert.Equal((uint)PacketError.GreatBuildingOpenConditionNotMet, await OpenAsync(client, QuestGatedBuilding));

        await _server.AddQuestAsync(client.CharacterId, OpeningQuest, QuestState.Completed);

        Assert.Equal(0u, await OpenAsync(client, QuestGatedBuilding));
    }

    [GameDataFact]
    public async Task A_building_gated_by_an_achievement_opens_once_the_achievement_is_done()
    {
        var client = _server.Connect(await _server.CreateCharacterAsync(level: 30));

        Assert.Equal((uint)PacketError.GreatBuildingOpenConditionNotMet, await OpenAsync(client, AchievementGatedBuilding));

        await _server.WithDbAsync(async db =>
        {
            db.Set<CharacterAchievement>().Add(new CharacterAchievement
            {
                CharacterId = client.CharacterId,
                AchievementId = OpeningAchievement,
            });
            await db.SaveChangesAsync();
        });

        Assert.Equal(0u, await OpenAsync(client, AchievementGatedBuilding));
    }

    [GameDataFact]
    public async Task A_building_gated_by_another_building_needs_that_building_at_the_required_step()
    {
        var client = _server.Connect(await _server.CreateCharacterAsync(level: 40));

        Assert.Equal((uint)PacketError.GreatBuildingOpenConditionNotMet, await OpenAsync(client, BuildingGatedBuilding));

        await SetBuildingAsync(client.CharacterId, QuestGatedBuilding, level: 1);

        Assert.Equal(0u, await OpenAsync(client, BuildingGatedBuilding));
    }

    [GameDataFact]
    public async Task A_step_with_a_building_condition_is_refused_until_it_holds_and_nothing_is_spent()
    {
        var client = _server.Connect(await _server.CreateCharacterAsync(level: 40));
        await SetBuildingAsync(client.CharacterId, QuestGatedBuilding, level: 1);
        await client.RunAsync<InventoryService>(async (inventory, _) =>
        {
            await inventory.AddCurrencyAsync(client.CharacterId, GoldMoneyId, Step2Gold);
            await inventory.SaveAsync();
        });

        Assert.Equal((uint)PacketError.GreatBuildingUpgradeConditionNotMet, await UpgradeAsync(client, QuestGatedBuilding));
        Assert.Empty(client.Received<GAME_CLIENT_UPGRADE_BUILDING_REQUEST>(PacketType.GameClientUpgradeBuildingRequest)
            .SelectMany(reply => reply.CostInfo));

        await SetBuildingAsync(client.CharacterId, BuildingGatedBuilding, level: 1);

        Assert.Equal(0u, await UpgradeAsync(client, QuestGatedBuilding));
    }
}
