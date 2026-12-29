using Mistgate.Domain.Social;
using Mistgate.Game;
using Mistgate.Game.Auth;
using Mistgate.Game.Characters;
using Mistgate.Game.Chatting;
using Mistgate.Game.Cluster;
using Mistgate.Game.GuildWars;
using Mistgate.Game.Social;
using Mistgate.Game.World;
using Mistgate.Game.WorldServers;
using Mistgate.Protocol;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Cluster;

/// <summary>
/// Two nodes sharing a hub (<see cref="ClusterNodes"/>): what one node does reaches the players and state of the other.
/// </summary>
public sealed class ClusterNodeTests
{
    /// <summary>The cross-server Domination world, hosted by node a.</summary>
    private const int DominationWorld = 900;

    [GameDataFact]
    public async Task Whisper_reaches_a_player_on_another_node()
    {
        await using var nodes = await ClusterNodes.StartAsync();
        var aliceId = await nodes.A.CreateCharacterAsync();
        var bobId = await nodes.A.CreateCharacterAsync();
        var alice = nodes.A.Connect(aliceId);
        var bob = nodes.B.Connect(bobId);
        await alice.EnterWorldAsync(ClusterNodes.Stage, 0, 0, ClusterNodes.WorldA);
        await bob.EnterWorldAsync(ClusterNodes.Stage, 0, 0, ClusterNodes.WorldB);
        alice.ClearSent();
        bob.ClearSent();
        var sender = await nodes.A.CharacterAsync(aliceId);
        var recipient = await nodes.A.CharacterAsync(bobId);

        await alice.RunAsync<ChatService>(async (chat, _) =>
            Assert.Equal(0, await chat.WhisperAsync(sender, recipient, "over the wire")));

        var whisper = Assert.Single(bob.Received<GAME_CLIENT_CHATMSG>(PacketType.GameClientChatmsg));
        Assert.Equal("over the wire", whisper.Msg);
        Assert.Equal((ulong)aliceId, whisper.ChatHeader.Uid);

        // The sender's echo stays local.
        Assert.Single(alice.Received<GAME_CLIENT_CHATMSG>(PacketType.GameClientChatmsg));
    }

    [GameDataFact]
    public async Task Presence_directory_shows_players_of_other_nodes_to_friends()
    {
        await using var nodes = await ClusterNodes.StartAsync();
        var aliceId = await nodes.A.CreateCharacterAsync();
        var bobId = await nodes.A.CreateCharacterAsync(level: 5);
        await nodes.A.WithDbAsync(db =>
        {
            db.Set<Friendship>().Add(new Friendship { CharacterId = aliceId, FriendId = bobId });
            return db.SaveChangesAsync();
        });
        await nodes.B.Connect(bobId).EnterWorldAsync(ClusterNodes.Stage, 0, 0, ClusterNodes.WorldB, level: 42);

        var location = await nodes.A.Get<PresenceDirectoryRegistry>().LocateAsync(bobId);
        List<_friend_info> friendList = [];
        await nodes.A.Connect(aliceId).RunAsync<FriendService>(async (friends, _) =>
            friendList = await friends.ListAsync(aliceId));

        Assert.NotNull(location);
        Assert.Equal("b", location.NodeId);
        Assert.Equal(ClusterNodes.WorldB, location.PlayWorldId);

        var bob = Assert.Single(friendList);
        Assert.True(bob.Online);

        // The live level from node b, not the saved 5.
        Assert.Equal(42, bob.FriendInfoBase.Level);
        Assert.Equal(ClusterNodes.Stage, bob.FriendInfoBase.Stageid);
    }

    [GameDataFact]
    public async Task Fan_outs_reach_every_node()
    {
        await using var nodes = await ClusterNodes.StartAsync();
        var bobId = await nodes.A.CreateCharacterAsync();
        var bob = nodes.B.Connect(bobId);
        await bob.EnterWorldAsync(ClusterNodes.Stage, 0, 0, ClusterNodes.WorldB);
        bob.ClearSent();
        var sender = nodes.A.Connect(await nodes.A.CreateCharacterAsync());

        // Friend notices go to a list of characters, a guild war announcement to everyone.
        var friendNotice = new WORLD_CLIENT_FRIEND_ENTER_NOTIFY { EnterFriendUid = 7 };
        await sender.RunAsync<PresenceService>((presence, _) =>
            presence.SendManyAsync([bobId], PacketType.WorldClientFriendEnterNotify, friendNotice));
        await nodes.A.Get<WorldService>().SendAllAsync(
            PacketType.WorldClientNtfStrongPointStatus,
            new WORLD_CLIENT_NTF_STRONG_POINT_STATUS());

        Assert.Single(bob.Received<WORLD_CLIENT_FRIEND_ENTER_NOTIFY>(PacketType.WorldClientFriendEnterNotify));
        Assert.Single(bob.Received<WORLD_CLIENT_NTF_STRONG_POINT_STATUS>(PacketType.WorldClientNtfStrongPointStatus));
    }

    [GameDataFact]
    public async Task Ticket_issued_on_one_node_is_redeemed_once_on_another()
    {
        await using var nodes = await ClusterNodes.StartAsync();
        var key = await nodes.A.Get<AuthTickets>().IssueAsync(77, worldId: ClusterNodes.WorldB);

        var ticket = await nodes.B.Get<AuthTickets>().RedeemAsync(key);
        var secondRedeem = await nodes.A.Get<AuthTickets>().RedeemAsync(key);

        Assert.NotNull(ticket);
        Assert.Equal(77, ticket.AccountId);
        Assert.Equal(ClusterNodes.WorldB, ticket.WorldId);

        // One-shot, cluster-wide.
        Assert.Null(secondRedeem);
    }

    [GameDataFact]
    public async Task Transit_and_visit_issued_on_one_node_are_picked_up_by_the_target_node()
    {
        await using var nodes = await ClusterNodes.StartAsync();
        var home = nodes.A.Get<WorldRegistry>();
        var target = nodes.B.Get<WorldRegistry>();
        var visit = new WorldVisit
        {
            CharacterId = 501,
            AccountId = 50,
            HomeWorldId = ClusterNodes.WorldA,
            TargetWorldId = ClusterNodes.WorldB,
            Kind = TransServerType.Expedition,
            EndsAt = UnixTime.Now + 600,
            LifeCount = 3,
        };

        await home.BeginVisitAsync(visit);
        var transit = new WorldTransit(50, 501, TransServerType.Expedition, ClusterNodes.WorldB, UnixTime.Now);
        await home.IssueTransitAsync(transit);

        // The departure node does not keep it.
        Assert.Null(home.VisitOf(501));
        Assert.Equal(ClusterNodes.WorldB, (await target.TakeTransitAsync(50))?.WorldId);

        // Taken.
        Assert.Null(await home.TransitOfAsync(50));

        var adopted = await target.AdoptVisitAsync(501);
        Assert.Equal(3, adopted?.LifeCount);
        Assert.Same(adopted, target.VisitOf(501));
        Assert.NotNull(await target.EndVisitAsync(501));

        // Ended everywhere.
        Assert.Null(await home.AdoptVisitAsync(501));

        Assert.Equal(
            (ClusterNodes.HostB, ClusterNodes.PortB),
            (home.HostOf(ClusterNodes.WorldB), home.PortOf(ClusterNodes.WorldB)));
        Assert.Equal(
            (ClusterNodes.HostA, ClusterNodes.PortA),
            (target.HostOf(DominationWorld), target.PortOf(DominationWorld)));
    }

    [GameDataFact]
    public async Task A_lease_has_exactly_one_holder()
    {
        await using var nodes = await ClusterNodes.StartAsync();
        var leasesA = nodes.A.Get<ClusterLeaseRegistry>();
        var leasesB = nodes.B.Get<ClusterLeaseRegistry>();
        var runs = 0;

        Task Job()
        {
            runs++;
            return Task.CompletedTask;
        }

        var ranA = await leasesA.RunExclusiveAsync("daily-job", Job);
        var ranB = await leasesB.RunExclusiveAsync("daily-job", Job);

        Assert.True(ranA ^ ranB);
        Assert.Equal(1, runs);

        // The holder keeps it.
        Assert.True(await leasesA.RunExclusiveAsync("daily-job", Job));
        Assert.Equal("a", await leasesB.HolderAsync("daily-job"));

        await leasesA.ReleaseAsync("daily-job");

        Assert.True(await leasesB.TryAcquireAsync("daily-job"));
        Assert.False(await leasesA.TryAcquireAsync("daily-job"));
    }

    [GameDataFact]
    public async Task Logging_in_on_another_node_closes_the_older_session()
    {
        await using var nodes = await ClusterNodes.StartAsync();
        var older = nodes.A.Connect(1).Session;
        var newer = nodes.B.Connect(2).Session;
        older.AccountId = newer.AccountId = 4242;

        await nodes.A.Get<AccountSessionRegistry>().ClaimAsync(older);
        await nodes.B.Get<AccountSessionRegistry>().ClaimAsync(newer);

        Assert.True(older.CloseRequested);
        Assert.False(newer.CloseRequested);
        Assert.Null(nodes.A.Get<AccountSessionRegistry>().Local(4242));
        Assert.Same(newer, nodes.B.Get<AccountSessionRegistry>().Local(4242));
    }

    [GameDataFact]
    public async Task A_world_is_hosted_by_one_node_only()
    {
        await using var nodes = await ClusterNodes.StartAsync();
        var duplicateConfig = ClusterNodes.Config("c", ClusterNodes.WorldA, crossServer: false);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            TestServer.StartNodeAsync(duplicateConfig, nodes.Hub, nodes.Database));

        Assert.Contains("world:1", exception.Message);
    }

    [GameDataFact]
    public async Task Server_list_and_visitor_counts_include_other_nodes()
    {
        await using var nodes = await ClusterNodes.StartAsync();
        var player = nodes.B.Connect(await nodes.A.CreateCharacterAsync());
        await player.EnterWorldAsync(ClusterNodes.Stage, 0, 0, ClusterNodes.WorldB);
        await nodes.B.Get<WorldRegistry>().BeginVisitAsync(new WorldVisit
        {
            CharacterId = 9001,
            AccountId = 90,
            HomeWorldId = ClusterNodes.WorldA,
            TargetWorldId = ClusterNodes.WorldB,
            Kind = TransServerType.Expedition,
        });

        await nodes.B.Get<ClusterNodeRegistry>().BeatAsync();
        await nodes.A.Get<ClusterNodeRegistry>().BeatAsync();

        var worlds = nodes.A.Get<WorldRegistry>();
        Assert.Equal(1, worlds.RemoteOnline(ClusterNodes.WorldB));
        Assert.Equal(1, worlds.VisitorCount(ClusterNodes.WorldB, TransServerType.Expedition));
        Assert.Equal(0, worlds.RemoteOnline(ClusterNodes.WorldA));
    }
}
