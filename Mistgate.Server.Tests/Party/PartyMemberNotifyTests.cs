using Mistgate.Game.Characters;
using Mistgate.Game.Combat;
using Mistgate.Game.Party;
using Mistgate.Game.Stats;
using Mistgate.Game.World;
using Mistgate.Protocol;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Party;

/// <summary>
/// The other members of a party see a member die and come back (NOTIFY_PARTY_MEMBER_ALIVE), reach a new level and move
/// to another stage (NOTIFY_PARTYMEMBER_INFO_UPDATE); the member itself gets none of these. The members in the same zone,
/// an instance included, follow its bars (SYNC_PARTY_MEMBER_INFO_IN_STAGE) whether or not it is in sight.
/// </summary>
public sealed class PartyMemberNotifyTests : IAsyncLifetime
{
    private const int Warrior = 1;
    private const int FieldStage = 101003010;
    private const int OtherStage = 101003020;

    private TestServer _server = null!;
    private TestClient _member = null!;
    private TestClient _mate = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _member = _server.Connect(await _server.CreateCharacterAsync(Warrior, level: 10));
        _mate = _server.Connect(await _server.CreateCharacterAsync(Warrior, level: 10));
        await _member.EnterWorldAsync(FieldStage, 0, 0, level: 10);
        await _mate.EnterWorldAsync(FieldStage, 5000, 0, level: 10);

        await _member.RunAsync<PartyService>(async (parties, _) =>
        {
            var party = await parties.CreateAsync(Player(_member), null, null);
            Assert.True(await parties.Registry.JoinAsync(party!, await parties.MemberForAsync(Player(_mate))));
        });

        _member.ClearSent();
        _mate.ClearSent();
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private PlayerEntity Player(TestClient client) => _server.Get<WorldService>().Find(client.CharacterId)!;

    [GameDataFact]
    public async Task A_member_dying_is_shown_to_the_party()
    {
        var member = Player(_member);
        member.SetHp(0);

        await _server.Get<PlayerDeathRegistry>().PlayerDiedAsync(_server.Get<WorldService>().ZoneOf(member)!, member, 0, 0);

        var alive = Assert.Single(_mate.Received<_packet_s_notify_party_member_alive>(PacketType.GameClientNotifyPartyMemberAlive));
        Assert.Equal(((ulong)_mate.CharacterId, (ulong)_member.CharacterId, false), (alive.ReceiveUserUid, alive.UserUid, alive.Alive));
        Assert.Empty(_member.Received<_packet_s_notify_party_member_alive>(PacketType.GameClientNotifyPartyMemberAlive));
    }

    [GameDataFact]
    public async Task A_member_reaching_a_new_level_is_shown_to_the_party()
    {
        await _member.RunAsync<ProgressionService>((progression, ctx) =>
            progression.AddExpAsync(ctx, _member.CharacterId, progression.RequiredExp(Warrior, 10)));

        var update = _mate.Received<_packet_s_notify_partymember_info_update>(PacketType.GameClientNotifyPartymemberInfoUpdate)
            .Last();
        Assert.Equal((_member.CharacterId, 11), (update.UpdatePartymemberId, update.Level));
        Assert.Empty(_member.Received<_packet_s_notify_partymember_info_update>(PacketType.GameClientNotifyPartymemberInfoUpdate));
    }

    [GameDataFact]
    public async Task A_member_moving_to_another_stage_is_shown_to_the_party()
    {
        await _member.EnterWorldAsync(OtherStage, 0, 0, level: 10);

        var update = _mate.Received<_packet_s_notify_partymember_info_update>(PacketType.GameClientNotifyPartymemberInfoUpdate)
            .Last();
        Assert.Equal((_member.CharacterId, OtherStage), (update.UpdatePartymemberId, update.Stageid));
    }

    [GameDataFact]
    public async Task A_member_s_bars_reach_the_party_in_its_instance()
    {
        var world = _server.Get<WorldService>();
        var instance = world.CreateInstanceZone(77_001, FieldStage);
        await EnterAsync(_member, instance);
        await EnterAsync(_mate, instance);
        var member = Player(_member);
        member.SetHp(member.MaxHp > 1 ? member.MaxHp / 2 : 1);
        _mate.ClearSent();

        await _server.Get<VitalsRegenRegistry>().PushAsync(member);

        var sync = Assert.Single(_mate.Received<_packet_s_sync_party_member_info>(PacketType.GameClientSyncPartyMemberInfoInStage));
        var bars = Assert.Single(sync.PartyMemberSyncInfo);
        Assert.Equal(((ulong)_mate.CharacterId, (ulong)_member.CharacterId), (sync.ReceiveUserUid, bars.MemberUid));
        Assert.Equal(((uint)member.Hp, (uint)member.MaxHp, true), (bars.Hp, bars.MaxHp, bars.Alive));
        Assert.Empty(_member.Received<_packet_s_sync_party_member_info>(PacketType.GameClientSyncPartyMemberInfoInStage));
    }

    [GameDataFact]
    public async Task A_member_s_bars_skip_the_members_in_another_zone()
    {
        await _mate.EnterWorldAsync(OtherStage, 0, 0, level: 10);
        _mate.ClearSent();

        await _server.Get<VitalsRegenRegistry>().PushAsync(Player(_member));

        Assert.Empty(_mate.Received<_packet_s_sync_party_member_info>(PacketType.GameClientSyncPartyMemberInfoInStage));
    }

    private async Task EnterAsync(TestClient client, Zone zone)
    {
        var player = new PlayerEntity
        {
            Session = client.Session,
            CharacterId = client.CharacterId,
            ZoneUid = 0,
            Name = $"T{client.CharacterId}",
            Position = new _vector3(),
            Level = 10,
        };

        await _server.Get<WorldService>().EnterAsync(player, zone);
    }
}
