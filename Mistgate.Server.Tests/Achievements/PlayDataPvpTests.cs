using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Progress;
using Mistgate.Game.Combat;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Combat.Spawning;
using Mistgate.Game.PlayerKill;
using Mistgate.Game.World;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Fame;
using Mistgate.Server.Tests.Combat;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Achievements;

/// <summary>
/// Deaths and player kills on the play-data counters: a player kill counts for the killer (and as a sinner / bounty kill
/// when the victim was chaotic / wanted), the victim counts a death and a death to a player, and the "Defeat users" fame
/// quest scores the kills.
/// </summary>
public sealed class PlayDataPvpTests : IAsyncLifetime
{
    private const int FieldStage = 300330;
    private const int Level = 50;

    private const int PlayersKilled = 3601;
    private const int SinnersKilled = 3801;
    private const int BountiesKilled = 3603;
    private const int Deaths = 401;
    private const int DeathsToPlayers = 4150;

    private const int DefeatUsersFameQuest = 20101;
    private const int DefeatUsersScore = 5;

    private TestServer _server = null!;
    private TestClient _killerClient = null!;
    private TestClient _victimClient = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _killerClient = _server.Connect(await _server.CreateCharacterAsync(level: Level));
        _victimClient = _server.Connect(await _server.CreateCharacterAsync(level: Level));
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private static PlayerEntity Enter(Zone zone, TestClient client, int grade = PvpRulesRegistry.NeutralGrade)
    {
        var player = new PlayerEntity
        {
            Session = client.Session,
            CharacterId = client.CharacterId,
            ZoneUid = zone.Uid,
            Name = $"P{client.CharacterId}",
            ClassId = 1,
            Level = Level,
            Hp = 0,
            MaxHp = 1000,
            PkGrade = grade,
        };
        zone.Players[player.CharacterId] = player;

        return player;
    }

    private Task<long> CountAsync(long characterId, int playDataId)
    {
        return _server.WithDbAsync(db => db.Set<CharacterPlayData>()
            .Where(playData => playData.CharacterId == characterId && playData.PlayDataId == playDataId)
            .Select(playData => playData.Count)
            .SingleOrDefaultAsync());
    }

    private async Task KillAsync(Zone zone, PlayerEntity victim, PlayerEntity killer)
    {
        killer.Hp = killer.MaxHp;

        await _server.Get<PlayerDeathRegistry>().PlayerDiedAsync(zone, victim, EntityTypes.User, (ulong)killer.CharacterId);
    }

    [GameDataFact]
    public async Task A_player_kill_counts_for_the_killer_and_the_defeat_users_fame_quest_scores_it()
    {
        var zone = new Zone(93_001, FieldStage);
        var victim = Enter(zone, _victimClient);
        var killer = Enter(zone, _killerClient);

        await KillAsync(zone, victim, killer);

        Assert.Equal(1, await CountAsync(killer.CharacterId, PlayersKilled));
        Assert.Equal(0, await CountAsync(killer.CharacterId, SinnersKilled));
        Assert.Equal(0, await CountAsync(killer.CharacterId, BountiesKilled));

        await _killerClient.SendAsync<FameListHandler>(new CLIENT_GAME_FAME_LIST());

        var fameQuests = _killerClient.Received<GAME_CLIENT_FAME_DATA>(PacketType.GameClientFameData)
            .SelectMany(data => data.FameData.FameQuestList)
            .ToList();
        var defeatUsers = Assert.Single(fameQuests, quest => quest.FameQuestId == DefeatUsersFameQuest);
        Assert.Equal((ulong)DefeatUsersScore, defeatUsers.FameScore);

        var rank = Assert.Single(_killerClient.Received<GAME_CLIENT_FAME_RANK>(PacketType.GameClientFameRank));
        Assert.True(rank.Score >= DefeatUsersScore);
    }

    [GameDataFact]
    public async Task The_victim_counts_a_death_and_a_death_to_a_player()
    {
        var zone = new Zone(93_002, FieldStage);
        var victim = Enter(zone, _victimClient);
        var killer = Enter(zone, _killerClient);

        await KillAsync(zone, victim, killer);

        Assert.Equal(1, await CountAsync(victim.CharacterId, Deaths));
        Assert.Equal(1, await CountAsync(victim.CharacterId, DeathsToPlayers));
        Assert.Equal(0, await CountAsync(victim.CharacterId, PlayersKilled));
    }

    [GameDataFact]
    public async Task Killing_a_chaotic_wanted_player_counts_a_sinner_kill_and_a_bounty_kill()
    {
        var zone = new Zone(93_003, FieldStage);
        var chaoticGrade = _server.Get<PvpRulesRegistry>().Grade(5)!.Grade;
        var victim = Enter(zone, _victimClient, chaoticGrade);
        victim.WantedUntil = DateTime.UtcNow.AddHours(1);
        var killer = Enter(zone, _killerClient);

        await KillAsync(zone, victim, killer);

        Assert.Equal(1, await CountAsync(killer.CharacterId, PlayersKilled));
        Assert.Equal(1, await CountAsync(killer.CharacterId, SinnersKilled));
        Assert.Equal(1, await CountAsync(killer.CharacterId, BountiesKilled));
    }

    [GameDataFact]
    public async Task A_death_to_a_monster_counts_a_death_but_not_a_death_to_a_player()
    {
        var zone = new Zone(93_004, FieldStage);
        var victim = Enter(zone, _victimClient);
        var monster = new MonsterEntity
        {
            Uid = 9_101,
            ZoneUid = zone.Uid,
            Template = TestMonsters.Template(),
            Spawn = new MonsterSpawnPoint(1, 1, 0, 0, 0, 0, 1, TimeSpan.Zero, "test"),
            Home = new(),
            Hp = 100,
        };
        zone.Monsters[monster.Uid] = monster;

        await _server.Get<PlayerDeathRegistry>().PlayerDiedAsync(zone, victim, monster);

        Assert.Equal(1, await CountAsync(victim.CharacterId, Deaths));
        Assert.Equal(0, await CountAsync(victim.CharacterId, DeathsToPlayers));
    }
}
