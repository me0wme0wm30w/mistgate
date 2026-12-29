using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Characters;
using Mistgate.Game.Buffs;
using Mistgate.Game.Combat.Totems;
using Mistgate.Game.PlayerKill;
using Mistgate.Game.World;
using Mistgate.Protocol;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.PlayerKill;

/// <summary>
/// A totem step without damage numbers lays its debuffs on the players the owner may hit, and counts as an aggression
/// exactly as a hit does.
/// </summary>
public sealed class TotemAggressionTests : IAsyncLifetime
{
    /// <summary>An open field where players may fight.</summary>
    private const int PvpField = 300330;

    private const int Hostile = 3;
    private const int HealthyHp = 1_000_000;

    /// <summary>Passive 400817 raises totem 300015, whose steps lay "Ominous Land" (400811) on enemies around it.</summary>
    private const int OminousRaise = 270000705;

    private const int OminousLand = 400811;

    private TestServer _server = null!;
    private TestClient _ownerClient = null!;
    private TestClient _victimClient = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _ownerClient = _server.Connect(await _server.CreateCharacterAsync(level: 50));
        _victimClient = _server.Connect(await _server.CreateCharacterAsync(classId: 3, level: 50));
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private static PlayerEntity Enter(Zone zone, TestClient client, float x)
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
            Position = new _vector3 { X = x },
        };
        zone.Players[player.CharacterId] = player;

        return player;
    }

    private Task SetHostileAsync(long characterId) =>
        _server.WithDbAsync(async db =>
        {
            var profile = await db.Set<CharacterProfile>().FirstOrDefaultAsync(row => row.CharacterId == characterId);
            if (profile is null)
            {
                profile = new CharacterProfile { CharacterId = characterId };
                db.Set<CharacterProfile>().Add(profile);
            }

            profile.PlayerKillMode = Hostile;
            await db.SaveChangesAsync();
        });

    [GameDataFact]
    public async Task A_debuffing_totem_marks_its_owner_as_aggressor()
    {
        var zone = new Zone(92_001, PvpField);
        var owner = Enter(zone, _ownerClient, 0);
        var victim = Enter(zone, _victimClient, 200);
        await SetHostileAsync(owner.CharacterId);

        var plan = _server.Get<PassiveTotemRegistry>().Plan(OminousRaise)!;
        var totem = new PassiveTotem(1, owner, plan, new _vector3(), 1, DateTime.UtcNow);

        await _ownerClient.RunAsync<TotemStrikeService>((strikes, ctx) => strikes.StrikeAsync(ctx, zone, totem, owner, plan.Steps[0]));

        Assert.True(_server.Get<BuffRegistry>().Has(BuffRegistry.Player(victim.CharacterId), OminousLand));
        Assert.True(_server.Get<PkAggressorRegistry>().IsAggressor(owner.CharacterId, DateTime.UtcNow));
    }
}
