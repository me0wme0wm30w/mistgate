using Mistgate.Game.Party;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.World.Party;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Social;

/// <summary>
/// CLIENT_WORLD_GET_PARTY_INFO: the caller's own party in full; another party only when it is publicly listed (not
/// hidden, no password). A hidden or locked party of others answers like an unknown one.
/// </summary>
public sealed class PartyInfoTests : IAsyncLifetime
{
    private TestServer _server = null!;
    private TestClient _caller = null!;
    private TestClient _leader = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _caller = _server.Connect(await _server.CreateCharacterAsync());
        _leader = _server.Connect(await _server.CreateCharacterAsync());
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private PartyGroup CreateParty(TestClient leader, bool hidden = false, string password = "")
    {
        var member = new PartyMember { CharacterId = leader.CharacterId, Session = leader.Session, Name = $"L{leader.CharacterId}" };
        var attribute = new _party_attribute { IsHiddenMode = hidden };

        return _server.Get<PartyRegistry>().Create(member, attribute, password)!;
    }

    private async Task<_packet_s_party_info> AskAsync(ulong partyUid)
    {
        await _caller.SendAsync<GetPartyInfoHandler>(new _packet_s_party_info { PartyUid = partyUid });

        return _caller.Received<_packet_s_party_info>(PacketType.GameClientPartyInfo).Last();
    }

    [GameDataFact]
    public async Task A_listed_party_of_others_is_shown()
    {
        var party = CreateParty(_leader);

        var reply = await AskAsync((ulong)party.Uid);

        Assert.Equal((ulong)party.Uid, reply.PartyUid);
        Assert.NotNull(reply.TotalPartyInfo);
    }

    [GameDataTheory]
    [InlineData(true, "")]
    [InlineData(false, "secret")]
    public async Task A_hidden_or_locked_party_of_others_is_not_shown(bool hidden, string password)
    {
        var party = CreateParty(_leader, hidden, password);

        var reply = await AskAsync((ulong)party.Uid);

        Assert.Equal(0UL, reply.PartyUid);
        Assert.Null(reply.TotalPartyInfo);
    }

    [GameDataFact]
    public async Task The_callers_own_hidden_locked_party_is_shown()
    {
        var party = CreateParty(_caller, hidden: true, password: "secret");

        Assert.Equal((ulong)party.Uid, (await AskAsync((ulong)party.Uid)).PartyUid);
        Assert.Equal((ulong)party.Uid, (await AskAsync(0)).PartyUid);
    }
}
