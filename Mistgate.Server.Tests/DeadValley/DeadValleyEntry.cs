using Microsoft.Extensions.Logging.Abstractions;
using Mistgate.Game.DeadValley;
using Mistgate.Game.Instances;
using Mistgate.Game.World;
using Mistgate.Net;
using Mistgate.Net.Crypto;
using Mistgate.Protocol;
using Mistgate.Server.Tests.Infrastructure;

namespace Mistgate.Server.Tests.DeadValley;

/// <summary>
/// Puts a test character into a Dead Valley battle the way the game does (in the world, a running valley stay, then the
/// zone's arrival).
/// </summary>
public static class DeadValleyEntry
{
    /// <summary>
    /// The valley zone a character warps into: the shared open-world zone of the valley stage (fixed uid, never torn
    /// down), as the entry request resolves it.
    /// </summary>
    public static Zone SharedZone(TestServer server, long characterId) =>
        server.Get<InstanceRegistry>().ZoneForEnter(characterId, server.Get<DeadValleyRulesRegistry>().StageId);

    public static async Task<PlayerEntity> EnterAsync(TestServer server, TestClient client, Zone zone, int classId)
    {
        var player = new PlayerEntity
        {
            Session = client.Session,
            CharacterId = client.CharacterId,
            ZoneUid = zone.Uid,
            Name = $"P{client.CharacterId}",
            ClassId = classId,
            Position = new _vector3 { X = 100, Y = 200, Z = 30 },
        };

        await server.Get<WorldService>().EnterAsync(player, zone);
        await JoinAsync(server, client, player, zone);

        return player;
    }

    /// <summary>A running valley stay for the client's character, then <paramref name="player"/> arrives in the zone.</summary>
    public static async Task JoinAsync(TestServer server, TestClient client, PlayerEntity player, Zone zone)
    {
        var info = server.Get<DeadValleyRulesRegistry>().Info!;

        await client.RunAsync<DungeonService>((dungeons, _) => dungeons.EnterAsync(
            client.CharacterId,
            DungeonService.DeadValley,
            info.Int("InfoId"),
            info.Int("StageId"),
            0,
            0,
            0,
            0,
            0,
            0,
            info.Int("BattleTime")));

        await client.RunAsync<DeadValleyEntryService>((entry, _) => entry.OnEnteredAsync(player, zone));
    }

    /// <summary>A fighter put on <paramref name="fighter"/>'s team of its battle (no client behind it).</summary>
    public static PlayerEntity AddTeammate(TestServer server, PlayerEntity fighter)
    {
        var battles = server.Get<DeadValleyBattleRegistry>();
        var battle = battles.Battles.Single(battle => battle.Find(fighter.CharacterId) is not null);
        var teammate = new PlayerEntity
        {
            Session = new Session(new MemoryStream(), "Test", "test", new PacketCipherKey(new byte[16]), NullLogger.Instance),
            CharacterId = fighter.CharacterId + 1_000_000,
            Name = "Teammate",
            ZoneUid = fighter.ZoneUid,
        };

        lock (battle)
        {
            var joined = DeadValleyFighter.Of(teammate, battles.Fighter(fighter.CharacterId)!.Team);
            battle.Restore(joined);
        }

        return teammate;
    }
}
