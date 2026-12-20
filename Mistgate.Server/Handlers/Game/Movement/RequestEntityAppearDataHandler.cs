using Mistgate.Game.Combat;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.World;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Movement;

/// <summary>
/// Client asks for the appearance of one entity it can see (e.g. after a missed appear): resend it — APPEAR_NPC for a
/// monster (target_entitytype 2), APPEAR_USER for a player.
/// </summary>
[Packet(PacketType.ClientGameRequestEntityAppearData)]
public sealed class RequestEntityAppearDataHandler(WorldService world, MonsterAiRegistry monsters)
    : PacketHandler<CLIENT_GAME_REQUEST_ENTITY_APPEAR_DATA>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_REQUEST_ENTITY_APPEAR_DATA req)
    {
        if (req.TargetEntitytype == EntityTypes.Monster)
        {
            await SendMonsterAsync(ctx, req.TargetUid);
            return;
        }

        if (world.Find((long)req.TargetUid) is { } target)
        {
            var (id, appear) = target.AppearPacket();
            await ctx.SendAsync(id, appear);
        }
    }

    private async Task SendMonsterAsync(PacketContext ctx, ulong monsterUid)
    {
        if (ctx.Session.CharacterId is not { } characterId || world.Find(characterId) is not { } me) return;
        if (monsters.Find(me, monsterUid) is not { Dead: false } monster) return;

        await ctx.SendAsync(PacketType.GameClientAppearNpc, monster.ToAppear(created: false));
    }
}
