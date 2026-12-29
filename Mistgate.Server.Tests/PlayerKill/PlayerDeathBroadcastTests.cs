using Mistgate.Game.Combat;
using Mistgate.Game.World;
using Mistgate.Protocol;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.PlayerKill;

/// <summary>
/// A player's death reaches the players who see it (BROADCAST_DIE_USER with its killer), as its revival does; the victim
/// itself gets GAME_CLIENT_DIE.
/// </summary>
public sealed class PlayerDeathBroadcastTests : IAsyncLifetime
{
    private const int FieldStage = 101003010;

    private TestServer _server = null!;
    private TestClient _victim = null!;
    private TestClient _bystander = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _victim = _server.Connect(await _server.CreateCharacterAsync(level: 10));
        _bystander = _server.Connect(await _server.CreateCharacterAsync(level: 10));
        await _victim.EnterWorldAsync(FieldStage, 0, 0, level: 10);
        await _bystander.EnterWorldAsync(FieldStage, 100, 0, level: 10);
        _victim.ClearSent();
        _bystander.ClearSent();
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    [GameDataFact]
    public async Task The_players_around_see_a_player_die_with_its_killer()
    {
        var world = _server.Get<WorldService>();
        var victim = world.Find(_victim.CharacterId)!;
        var killer = (ulong)_bystander.CharacterId;

        await _server.Get<PlayerDeathRegistry>().PlayerDiedAsync(world.ZoneOf(victim)!, victim, EntityTypes.User, killer);

        var died = Assert.Single(_bystander.Received<_packet_s_dieuser>(PacketType.GameClientBroadcastDieUser));
        Assert.Equal(((ulong)_victim.CharacterId, EntityTypes.User, killer), (died.Uid, died.AttackerType, died.AttackerUid));
        Assert.Single(_victim.Received<_packet_game_client_die>(PacketType.GameClientDie));
        Assert.Empty(_victim.Received<_packet_s_dieuser>(PacketType.GameClientBroadcastDieUser));
    }
}
