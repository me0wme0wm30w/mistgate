using Mistgate.Game.DeadValley;
using Mistgate.Game.World;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.User;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.DeadValley;

/// <summary>
/// Reviving another player (CLIENT_GAME_ONE_USER_REBIRTH) in the Dead Valley: yourself or an enemy is refused, and only
/// reviving a teammate of the same battle scores.
/// </summary>
public sealed class DeadValleyRevivalTests : IAsyncLifetime
{
    private TestServer _server = null!;

    private TestClient _reviver = null!;

    private TestClient _enemy = null!;

    private bool _populated;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _reviver = _server.Connect(await _server.CreateCharacterAsync(classId: 1));
        _enemy = _server.Connect(await _server.CreateCharacterAsync(classId: 3));
        _populated = _server.Get<DeadValleyRulesRegistry>().Info is not null;
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private DeadValleyBattleRegistry Battles => _server.Get<DeadValleyBattleRegistry>();

    private async Task<PlayerEntity> FighterAsync(TestClient client)
    {
        var world = _server.Get<WorldService>();
        var stageId = _server.Get<DeadValleyRulesRegistry>().StageId;
        await client.EnterWorldAsync(stageId, 100, 200);

        var player = world.Find(client.CharacterId)!;
        player.Hp = 100;
        await DeadValleyEntry.JoinAsync(_server, client, player, world.ZoneFor(0, stageId));

        return player;
    }

    private async Task<GAME_CLIENT_ONE_USER_REBIRTH> ReviveAsync(PlayerEntity target)
    {
        target.Hp = 0;
        _reviver.ClearSent();
        await _reviver.SendAsync<OneUserRebirthHandler>(new CLIENT_GAME_ONE_USER_REBIRTH { TargetUid = (ulong)target.CharacterId });

        return Assert.Single(_reviver.Received<GAME_CLIENT_ONE_USER_REBIRTH>(PacketType.GameClientOneUserRebirth));
    }

    [GameDataFact]
    public async Task Reviving_yourself_is_refused_and_scores_nothing()
    {
        if (!_populated) return;

        var reviver = await FighterAsync(_reviver);

        var reply = await ReviveAsync(reviver);

        Assert.NotEqual(0, reply.Result);
        Assert.Equal(0, reviver.Hp);
        Assert.Equal(0, Battles.Fighter(reviver.CharacterId)!.Score);
    }

    [GameDataFact]
    public async Task Reviving_an_enemy_fighter_is_refused_and_scores_nothing()
    {
        if (!_populated) return;

        var reviver = await FighterAsync(_reviver);
        var enemy = await FighterAsync(_enemy);

        var reply = await ReviveAsync(enemy);

        Assert.Equal((int)PacketError.OneUserRebirthTargetIsEnemy, reply.Result);
        Assert.Equal(0, enemy.Hp);
        Assert.Equal(0, Battles.Fighter(reviver.CharacterId)!.Score);
    }

    [GameDataFact]
    public async Task Reviving_a_teammate_scores_the_revival()
    {
        if (!_populated) return;

        var reviver = await FighterAsync(_reviver);
        var teammate = DeadValleyEntry.AddTeammate(_server, reviver);

        await Battles.OnRevivedAsync(reviver, teammate);

        Assert.Equal(_server.Get<DeadValleyRulesRegistry>().Revival(), Battles.Fighter(reviver.CharacterId)!.Score);
    }
}
