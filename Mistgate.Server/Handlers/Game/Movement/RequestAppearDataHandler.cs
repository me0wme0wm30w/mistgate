using Mistgate.Game.Combat;
using Mistgate.Game.World;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Movement;

/// <summary>
/// Client asks for the appearance of every visible entity of a type: entity_type 2 (monster) resends the monsters in
/// the player's area of interest (APPEAR_NPC), anything else resends all observers' APPEAR_USER.
/// </summary>
[Packet(PacketType.ClientGameRequestAppearData)]
public sealed class RequestAppearDataHandler(WorldService world) : PacketHandler<CLIENT_GAME_REQUEST_APPEAR_DATA>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_REQUEST_APPEAR_DATA req)
    {
        if (ctx.Session.CharacterId is not { } characterId || world.Find(characterId) is not { } me) return;

        if (req.EntityType == EntityTypes.Monster)
        {
            var monsters = world.Visible(me, EntityTypes.Monster).OfType<MonsterWorldEntity>();
            foreach (var monster in monsters)
            {
                await ctx.SendAsync(PacketType.GameClientAppearNpc, monster.Monster.ToAppear(created: false));
            }

            return;
        }

        foreach (var observer in world.Observers(me))
        {
            var (id, appear) = observer.AppearPacket();
            await ctx.SendAsync(id, appear);
        }
    }
}
