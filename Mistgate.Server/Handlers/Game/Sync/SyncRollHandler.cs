using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Sync;

/// <summary>
/// CLIENT_GAME_SYNC_ROLL {loc, direction, dest_loc, moveSpeed, anim_state} (dodge roll) -> GAME_CLIENT_SYNC_ROLL
/// echoing the
/// accepted movement. The client applies the reply's loc, so it must never be empty (an empty reply snaps the player to
/// 0,0,0).
/// </summary>
[Packet(PacketType.ClientGameSyncRoll)]
public sealed class SyncRollHandler(CharacterService characters) : PacketHandler<CLIENT_GAME_SYNC_ROLL>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_SYNC_ROLL req)
    {
        var end = req.DestLoc ?? req.Loc;
        if (ctx.Session.CharacterId is { } characterId && end is not null)
        {
            await characters.SaveLocationAsync(characterId, end.X, end.Y, end.Z);
        }

        var reply = new GAME_CLIENT_SYNC_ROLL
        {
            Result = 0,
            Loc = req.Loc,
            Direction = req.Direction,
            DestLoc = req.DestLoc,
            MoveSpeed = req.MoveSpeed,
            AnimState = req.AnimState,
            ServerTimeMs = (ulong)DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
        };
        await ctx.SendAsync(PacketType.GameClientSyncRoll, reply);
    }
}
