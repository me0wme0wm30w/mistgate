using Mistgate.Game.Bosses;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.Combat.Spawning;
using Mistgate.Game.Party;
using Mistgate.Game.World;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.WorldEvent;
using Mistgate.Server.Tests.Combat;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Bosses;

/// <summary>
/// World / event boss contribution end to end: damage dealt to a scheduled boss ranks its dealers in the contribution
/// replies, a kill records the final ranking for the zone and tells every contributor its rank.
/// </summary>
public sealed class BossContributionTests : IAsyncLifetime
{
    /// <summary>A boss-grade monster that EVENT_TIMELINE schedules (SpawnBossID).</summary>
    private const int EventBossId = 1000101;

    private const int FieldStage = 101003010;

    private TestServer _server = null!;

    private TestClient _first = null!;

    private TestClient _second = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _first = _server.Connect(await _server.CreateCharacterAsync());
        _second = _server.Connect(await _server.CreateCharacterAsync());

        await _first.EnterWorldAsync(FieldStage, 0, 0);
        await _second.EnterWorldAsync(FieldStage, 100, 0);
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private Zone Zone => _server.Get<WorldService>().ZoneFor(FieldStage);

    private PlayerEntity Player(TestClient client) => _server.Get<WorldService>().Find(client.CharacterId)!;

    private MonsterEntity AddBoss(ulong uid, params (long CharacterId, long Damage)[] damage)
    {
        var boss = new MonsterEntity
        {
            Uid = uid,
            ZoneUid = Zone.Uid,
            Template = TestMonsters.Template(grade: 5, maxHp: 1_000_000) with { MonsterId = EventBossId },
            Spawn = new MonsterSpawnPoint(1, 1, 0, 0, 0, 0, 1, TimeSpan.Zero, "test"),
            Home = new(),
            Hp = 1_000_000,
        };

        foreach (var (characterId, amount) in damage)
        {
            boss.DamageBy[characterId] = amount;
        }

        Zone.Monsters[uid] = boss;

        return boss;
    }

    private async Task<GAME_CLIENT_WORLD_BOSS_CONTRIBUTE_INFO> ContributeInfoAsync(TestClient client)
    {
        client.ClearSent();
        await client.SendAsync<WorldBossContributeInfoHandler>(new CLIENT_GAME_WORLD_BOSS_CONTRIBUTE_INFO());

        return Assert.Single(client.Received<GAME_CLIENT_WORLD_BOSS_CONTRIBUTE_INFO>(
            PacketType.GameClientWorldBossContributeInfo));
    }

    [GameDataFact]
    public async Task The_ranking_follows_the_damage_dealt_to_the_boss()
    {
        AddBoss(880_001, (_first.CharacterId, 300), (_second.CharacterId, 700));

        var reply = await ContributeInfoAsync(_first);

        Assert.Equal([(ulong)_second.CharacterId, (ulong)_first.CharacterId], reply.ContributeList.Select(entry => entry.UserUid));
        Assert.Equal([700u, 300u], reply.ContributeList.Select(entry => entry.Point));
        Assert.All(reply.ContributeList, entry => Assert.Equal(1000ul, entry.TotalPoint));

        Assert.Equal(2u, reply.MyContribute.Rank);
        Assert.Equal(300u, reply.MyContribute.Point);
    }

    [GameDataFact]
    public async Task A_party_counts_as_one_rank_and_lists_its_members_as_one_group()
    {
        AddBoss(880_002, (_first.CharacterId, 300), (_second.CharacterId, 700));
        var parties = _server.Get<PartyRegistry>();
        var party = parties.Create(Member(_first), new _party_attribute(), null)!;
        await parties.JoinAsync(party, Member(_second));

        var info = await ContributeInfoAsync(_first);

        var rank = Assert.Single(info.ContributeList);
        Assert.True(rank.IsParty);
        Assert.Equal(1000u, rank.Point);
        Assert.Equal((ulong)_second.CharacterId, rank.UserUid);
        Assert.Equal(1u, info.MyContribute.Rank);

        _first.ClearSent();
        await _first.SendAsync<BossContributeListHandler>(new CLIENT_GAME_BOSS_CONTRIBUTE_LIST());
        var list = Assert.Single(_first.Received<GAME_CLIENT_BOSS_CONTRIBUTE_LIST>(PacketType.GameClientBossContributeList));

        var group = Assert.Single(list.ContributeList);
        Assert.Equal([700u, 300u], group.ContributeInfo.Select(entry => entry.Point));
    }

    [GameDataFact]
    public async Task A_contributor_who_went_offline_keeps_its_rank_under_its_saved_name()
    {
        var offlineId = await _server.CreateCharacterAsync(level: 40);
        var saved = await _server.CharacterAsync(offlineId);
        AddBoss(880_004, (_first.CharacterId, 100), (offlineId, 900));

        var reply = await ContributeInfoAsync(_first);

        var top = reply.ContributeList[0];
        Assert.Equal((ulong)offlineId, top.UserUid);
        Assert.Equal(saved.Name, top.Nickname);
        Assert.Equal(40, top.Level);
    }

    [GameDataFact]
    public async Task Without_a_boss_fight_the_player_only_gets_its_own_empty_entry()
    {
        var reply = await ContributeInfoAsync(_first);

        Assert.Empty(reply.ContributeList);
        Assert.Equal(0u, reply.MyContribute.Rank);
        Assert.Equal((ulong)_first.CharacterId, reply.MyContribute.UserUid);
    }

    [GameDataFact]
    public async Task A_kill_records_the_final_ranking_and_tells_every_contributor_its_rank()
    {
        var boss = AddBoss(880_003, (_first.CharacterId, 200), (_second.CharacterId, 800));
        boss.Hp = 0;

        await _first.RunAsync<BossRewardService>((rewards, _) => rewards.RewardAsync(Player(_first), Zone, boss));
        Zone.Monsters.TryRemove(boss.Uid, out _);

        var firstNotice = Assert.Single(_first.Received<GAME_CLIENT_WORLD_BOSS_DROP_ITEM>(PacketType.GameClientWorldBossDropItem));
        var secondNotice = Assert.Single(_second.Received<GAME_CLIENT_WORLD_BOSS_DROP_ITEM>(PacketType.GameClientWorldBossDropItem));
        Assert.Equal(2, firstNotice.DropRank);
        Assert.Equal(1, secondNotice.DropRank);
        Assert.Equal(EventBossId, firstNotice.BossId);
        Assert.Equal(Player(_first).Name, secondNotice.LastAttackNickName);

        // Only the top rank receives a roll of the drop by default.
        Assert.Empty(firstNotice.Dropitems);
        Assert.Empty(firstNotice.CostInfos);

        // The boss is gone: the replies show the final ranking of the kill.
        var info = await ContributeInfoAsync(_first);
        Assert.Equal(2u, info.MyContribute.Rank);

        _first.ClearSent();
        await _first.SendAsync<BossDropItemListHandler>(new CLIENT_GAME_BOSS_DROP_ITEM_LIST());
        var drops = Assert.Single(_first.Received<GAME_CLIENT_BOSS_DROP_ITEM_LIST>(PacketType.GameClientBossDropItemList));
        Assert.Equal(
            [(ulong)_second.CharacterId, (ulong)_first.CharacterId],
            drops.ContributeDropItem.Select(entry => entry.UserContribute.UserUid));
    }

    [GameDataFact]
    public async Task An_expired_result_is_no_longer_shown()
    {
        var expired = new BossFightResult(
            Zone.Uid,
            new BossStanding(EventBossId, []),
            "Killer",
            new Dictionary<long, BossReward>(),
            DateTime.UtcNow.AddSeconds(-1));
        _server.Get<BossContributionRegistry>().Record(expired);

        var reply = await ContributeInfoAsync(_first);

        Assert.Empty(reply.ContributeList);
        Assert.Null(_server.Get<BossContributionRegistry>().Find(Zone.Uid, DateTime.UtcNow));
    }

    private static PartyMember Member(TestClient client) =>
        new() { CharacterId = client.CharacterId, Session = client.Session, Name = $"T{client.CharacterId}" };
}
