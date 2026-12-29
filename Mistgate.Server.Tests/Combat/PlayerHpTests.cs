using Mistgate.Game.Combat;
using Mistgate.Game.World;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Skill;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Combat;

/// <summary>
/// Every HP change of a player goes through one guard: heals and blows landing together lose no update, a heal never
/// raises a player at 0 HP, and only an explicit set (revival) does.
/// </summary>
public sealed class PlayerHpTests : IAsyncLifetime
{
    private const int FieldStage = 101003010;
    private const int Changes = 2000;

    private TestServer _server = null!;
    private TestClient _client = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _client = _server.Connect(await _server.CreateCharacterAsync(level: 50));
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private PlayerEntity NewPlayer(int hp, int maxHp) => new()
    {
        Session = _client.Session,
        CharacterId = _client.CharacterId,
        ZoneUid = 0,
        Name = "P",
        Hp = hp,
        MaxHp = maxHp,
    };

    [GameDataFact]
    public void A_heal_never_raises_a_player_at_zero_hp_but_a_set_does()
    {
        var player = NewPlayer(0, 1000);

        Assert.Equal(0, player.Heal(500));

        player.SetHp(1000);
        Assert.Equal(1000, player.Hp);
    }

    [GameDataFact]
    public void A_heal_stops_at_the_max_hp()
    {
        var player = NewPlayer(900, 1000);

        Assert.Equal(1000, player.Heal(500));
    }

    [GameDataFact]
    public void Heals_and_blows_landing_together_lose_no_update()
    {
        var player = NewPlayer(5000, 10_000);

        Parallel.For(0, Changes * 2, i =>
        {
            if (i % 2 == 0)
            {
                player.Heal(1);
            }
            else
            {
                player.TakeDamage(1);
            }
        });

        Assert.Equal(5000, player.Hp);
    }

    [GameDataFact]
    public async Task A_phasing_monster_hit_does_not_raise_a_player_at_zero_hp()
    {
        await _client.EnterWorldAsync(FieldStage, 0, 0);
        var player = _server.Get<WorldService>().Find(_client.CharacterId)!;
        player.SetHp(0);

        var attack = new _packet_c_attack_in_phasing { AttackerType = EntityTypes.Monster, Attacker = 7 };
        attack.Targets.Add(new _phasing_target_info { Targettype = EntityTypes.User, Targetid = (ulong)_client.CharacterId });
        await _client.SendAsync<AttackInPhasingHandler>(attack);

        Assert.Equal(0, player.Hp);
    }
}
