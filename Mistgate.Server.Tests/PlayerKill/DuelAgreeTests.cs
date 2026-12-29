using Mistgate.Game.Duel;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Duel;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.PlayerKill;

/// <summary>
/// A player is in one duel at a time: agreeing to a duel while either side already duels is refused (both sides are
/// told), and the duel
/// registry never starts a second duel for a duelist.
/// </summary>
public sealed class DuelAgreeTests : IAsyncLifetime
{
    private const int FieldStage = 101003010;

    private TestServer _server = null!;
    private TestClient _requester = null!;
    private TestClient _target = null!;
    private TestClient _third = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _requester = _server.Connect(await _server.CreateCharacterAsync(level: 50));
        _target = _server.Connect(await _server.CreateCharacterAsync(level: 50));
        _third = _server.Connect(await _server.CreateCharacterAsync(level: 50));

        await _requester.EnterWorldAsync(FieldStage, 0, 0);
        await _target.EnterWorldAsync(FieldStage, 50, 0);
        await _third.EnterWorldAsync(FieldStage, 100, 0);
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private DuelRegistry Duels => _server.Get<DuelRegistry>();

    private async Task<GAME_CLIENT_DUEL_REQUEST_AGREE> AgreeAsync()
    {
        Duels.Request(_requester.CharacterId, _target.CharacterId);

        var agree = new CLIENT_GAME_DUEL_REQUEST_AGREE { RequestUid = _requester.CharacterId, Agree = true };
        await _target.SendAsync<DuelRequestAgreeHandler>(agree);

        return _target.Received<GAME_CLIENT_DUEL_REQUEST_AGREE>(PacketType.GameClientDuelRequestAgree).Last();
    }

    /// <summary>What the requester was told about its request.</summary>
    private GAME_CLIENT_DUEL_REQUEST_AGREE RequesterReply() =>
        Assert.Single(_requester.Received<GAME_CLIENT_DUEL_REQUEST_AGREE>(PacketType.GameClientDuelRequestAgree));

    private void StartDuel(TestClient first, TestClient second) =>
        Duels.Start(first.CharacterId, second.CharacterId, DateTime.UtcNow.AddMinutes(3));

    [GameDataFact]
    public async Task Agreeing_while_already_in_a_duel_is_refused()
    {
        StartDuel(_target, _third);

        var reply = await AgreeAsync();

        Assert.Equal((int)PacketError.DuelAlreadyDuelState, reply.Result);
        Assert.Equal((int)PacketError.DuelTargetAlreadyDuelState, RequesterReply().Result);
        Assert.Equal(_third.CharacterId, Duels.Opponent(_target.CharacterId));
        Assert.False(Duels.InDuel(_requester.CharacterId));
    }

    [GameDataFact]
    public async Task Agreeing_to_a_requester_already_in_a_duel_is_refused()
    {
        StartDuel(_requester, _third);

        var reply = await AgreeAsync();

        Assert.Equal((int)PacketError.DuelTargetAlreadyDuelState, reply.Result);
        Assert.Equal((int)PacketError.DuelAlreadyDuelState, RequesterReply().Result);
        Assert.Equal(_third.CharacterId, Duels.Opponent(_requester.CharacterId));
        Assert.False(Duels.InDuel(_target.CharacterId));
    }

    [GameDataFact]
    public void The_registry_never_starts_a_second_duel_for_a_duelist()
    {
        StartDuel(_requester, _target);

        StartDuel(_target, _third);

        Assert.Equal(_requester.CharacterId, Duels.Opponent(_target.CharacterId));
        Assert.False(Duels.InDuel(_third.CharacterId));
    }
}
