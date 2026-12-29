using Microsoft.EntityFrameworkCore;
using Mistgate.Config;
using Mistgate.Domain.Characters;
using Mistgate.Game.Buffs;
using Mistgate.Game.Combat;
using Mistgate.Game.Combat.Pvp;
using Mistgate.Game.PlayerKill;
using Mistgate.Game.World;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Duel;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.PlayerKill;

/// <summary>
/// Safe areas: the stages whose STAGE.SafetyArea names a safe area have one around each safety revival spot on them;
/// inside, players cannot hurt each other, a death costs no PK consequence and no duel can start.
/// </summary>
public sealed class SafeAreaTests : IAsyncLifetime
{
    /// <summary>Snake Pit: PvP field with safe areas; its safety revival spot (scatter 1000) is in the village.</summary>
    private const int SnakePit = 103003010;

    private const float SpotX = -3868.2119f, SpotY = 8957.417f;
    private const float FarX = 12000f, FarY = -9000f;
    private const int Carnage = 4;
    private const int HealthyHp = 1_000_000;
    private const int Tries = 40;

    private TestServer _server = null!;
    private TestClient _attackerClient = null!;
    private TestClient _victimClient = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _attackerClient = _server.Connect(await _server.CreateCharacterAsync(level: 50));
        _victimClient = _server.Connect(await _server.CreateCharacterAsync(classId: 3, level: 50));
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private SafeAreaRegistry Areas => _server.Get<SafeAreaRegistry>();

    [GameDataFact]
    public void A_stage_with_safe_areas_has_one_around_each_safety_revival_spot_on_it()
    {
        var area = Assert.Single(Areas.Of(SnakePit));
        Assert.Equal(SpotX, area.X, 1);
        Assert.Equal(SpotY, area.Y, 1);
        Assert.Equal(_server.Get<ServerConfig>().SafeAreaRadius, area.Radius);

        // Secret Peak 1F: both entry revival spots
        Assert.Equal(2, Areas.Of(201400001).Count);
        Assert.True(Areas.Covers(201400001, 11277.666f, 13997.876f));
    }

    [GameDataFact]
    public void Stages_without_safe_areas_and_a_zero_radius_have_none()
    {
        Assert.Empty(Areas.Of(101001010)); // Bicheon Castle: no safe area file
        Assert.Empty(Areas.Of(300330)); // safe area file, but no safety revival spot on the stage

        var none = new SafeAreaRegistry(TestServer.Data, new ServerConfig { SafeAreaRadius = 0 });
        Assert.Empty(none.Of(SnakePit));
    }

    [GameDataFact]
    public void A_revival_scatter_wider_than_the_radius_keeps_its_width()
    {
        var small = new SafeAreaRegistry(TestServer.Data, new ServerConfig { SafeAreaRadius = 10 });

        Assert.Equal(1000f, Assert.Single(small.Of(SnakePit)).Radius);
    }

    [GameDataTheory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Nobody_is_hurt_when_either_side_stands_in_a_safe_area(bool attackerInside, bool victimInside)
    {
        var zone = new Zone(92_001, SnakePit);
        var attacker = Enter(zone, _attackerClient, attackerInside);
        var victim = Enter(zone, _victimClient, victimInside);
        await SetModeAsync(attacker.CharacterId, Carnage);

        for (var i = 0; i < Tries; i++)
        {
            await HitAsync(zone, attacker, victim);
        }

        Assert.Equal(HealthyHp, victim.Hp);
    }

    [GameDataFact]
    public async Task Outside_the_safe_areas_the_stage_rules_apply()
    {
        var zone = new Zone(92_002, SnakePit);
        var attacker = Enter(zone, _attackerClient, inside: false);
        var victim = Enter(zone, _victimClient, inside: false);
        await SetModeAsync(attacker.CharacterId, Carnage);

        for (var i = 0; i < Tries && victim.Hp == HealthyHp; i++)
        {
            await HitAsync(zone, attacker, victim);
        }

        Assert.True(victim.Hp < HealthyHp);
    }

    [GameDataFact]
    public async Task A_duel_cannot_be_asked_for_in_a_safe_area()
    {
        await _attackerClient.EnterWorldAsync(SnakePit, SpotX, SpotY);
        await _victimClient.EnterWorldAsync(SnakePit, SpotX + 100, SpotY);

        await _attackerClient.SendAsync<DuelRequestHandler>(
            new CLIENT_GAME_DUEL_REQUEST { TargetUid = _victimClient.CharacterId });

        var reply = Assert.Single(_attackerClient.Received<GAME_CLIENT_DUEL_REQUEST>(PacketType.GameClientDuelRequest));
        Assert.Equal((int)PacketError.DuelSafeStage, reply.Result);
    }

    private static PlayerEntity Enter(Zone zone, TestClient client, bool inside)
    {
        var player = new PlayerEntity
        {
            Session = client.Session,
            CharacterId = client.CharacterId,
            ZoneUid = zone.Uid,
            Name = $"P{client.CharacterId}",
            Level = 50,
            Hp = HealthyHp,
            MaxHp = HealthyHp,
            Position = inside ? new _vector3 { X = SpotX, Y = SpotY } : new _vector3 { X = FarX, Y = FarY },
        };
        zone.Players[player.CharacterId] = player;

        return player;
    }

    private Task SetModeAsync(long characterId, int mode) =>
        _server.WithDbAsync(async db =>
        {
            var profile = await db.Set<CharacterProfile>().FirstOrDefaultAsync(row => row.CharacterId == characterId);
            if (profile is null)
            {
                profile = new CharacterProfile { CharacterId = characterId };
                db.Set<CharacterProfile>().Add(profile);
            }

            profile.PlayerKillMode = mode;
            await db.SaveChangesAsync();
        });

    private Task HitAsync(Zone zone, PlayerEntity attacker, PlayerEntity victim)
    {
        var target = new _attack_target_info { Targettype = EntityTypes.User, Targetid = (ulong)victim.CharacterId };
        var strike = new PlayerStrike(
            attacker,
            0,
            1,
            null,
            500,
            SkillDamage.None,
            [],
            1,
            new BuffCaster(EntityTypes.User, (ulong)attacker.CharacterId, 500),
            false);

        return _attackerClient.RunAsync<PlayerHitService>((hits, _) => hits.HitTargetsAsync(zone, strike, [target]));
    }
}
