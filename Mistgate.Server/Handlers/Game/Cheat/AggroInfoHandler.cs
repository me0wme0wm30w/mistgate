using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.World;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Cheat;

/// <summary>
/// CLIENT_GAME_AGGRO_INFO {monster_uid} -> GAME_CLIENT_AGGRO_INFO: the threat list of a monster near the player (debug
/// view). Threat = damage dealt to it per character (MonsterEntity.DamageBy), the current target first; unknown monster
/// = empty list.
/// </summary>
[Packet(PacketType.ClientGameAggroInfo)]
public sealed class AggroInfoHandler(WorldService world, MonsterAiRegistry monsters)
    : PacketHandler<CLIENT_GAME_AGGRO_INFO>
{
    public override Task HandleAsync(PacketContext ctx, CLIENT_GAME_AGGRO_INFO req)
    {
        var reply = new GAME_CLIENT_AGGRO_INFO();

        if (ctx.Session.CharacterId is { } characterId
            && world.Find(characterId) is { } player
            && monsters.Find(player, req.MonsterUid) is { } monster)
        {
            List<KeyValuePair<long, long>> threat;
            lock (monster)
            {
                threat = monster.DamageBy.ToList();
            }

            var ranked = threat
                .OrderByDescending(entry => entry.Key == monster.TargetCharacterId)
                .ThenByDescending(entry => entry.Value);

            reply.AggroInfo.AddRange(ranked.Select(entry => new AGGRO_INFO
            {
                Uid = (ulong)entry.Key,
                EntityType = WorldService.EntityTypeUser,
                AggroPoint = (int)Math.Min(int.MaxValue, entry.Value),
            }));
        }

        return ctx.SendAsync(PacketType.GameClientAggroInfo, reply);
    }
}
