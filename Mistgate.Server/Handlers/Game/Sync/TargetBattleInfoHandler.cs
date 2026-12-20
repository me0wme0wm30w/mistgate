using Mistgate.Game.Combat;
using Mistgate.Game.Combat.Monsters;
using Mistgate.Game.World;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Sync;

/// <summary>
/// CLIENT_GAME_TARGET_BATTLE_INFO: the client selected a target. The target's current state is pushed so the target
/// frame is fresh: GAME_CLIENT_SYNC_USER for a player, GAME_CLIENT_SYNCNPC for a monster. There is no dedicated reply
/// id.
/// </summary>
[Packet(PacketType.ClientGameTargetBattleInfo)]
public sealed class TargetBattleInfoHandler(WorldService world, MonsterAiRegistry monsters)
    : PacketHandler<CLIENT_GAME_TARGET_BATTLE_INFO>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_TARGET_BATTLE_INFO req)
    {
        if (ctx.Session.CharacterId is not { } characterId || world.Find(characterId) is not { } me) return;

        if (req.EntityType == EntityTypes.Monster)
        {
            if (monsters.Find(me, req.EntityUid) is { Dead: false } monster)
            {
                await ctx.SendAsync(PacketType.GameClientSyncnpc, monster.ToSync());
            }

            return;
        }

        if (req.EntityType != WorldService.EntityTypeUser) return;

        if (world.Find((long)req.EntityUid) is { } target && me.ZoneUid == target.ZoneUid)
        {
            await ctx.SendAsync(PacketType.GameClientSyncUser, target.ToSync());
        }
    }
}
