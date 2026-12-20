using Mistgate.Game.Characters;
using Mistgate.Game.Quests;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Game.World;

/// <summary>
/// Player movement sync shared by every movement request (normal walking/running, Air Walk): move the entity and
/// broadcast it to observers (the sync state, e.g. Air Walk, is part of the packet), check quest arrival targets, and
/// persist the location at most every few seconds.
/// </summary>
public sealed class MovementService(WorldService world, CharacterService characters, QuestService quests)
{
    private static readonly TimeSpan SaveInterval = TimeSpan.FromSeconds(5);

    public async Task SyncAsync(PacketContext ctx, _packet_c_syncUser req)
    {
        if (ctx.Session.CharacterId is not { } characterId || world.Find(characterId) is not { } player)
        {
            return;
        }

        await world.MoveAsync(player, req);

        if (req.Loc is not { } location)
        {
            return;
        }

        await quests.CheckArrivalAsync(ctx, characterId, location.X, location.Y);

        if (DateTime.UtcNow - ctx.Session.LastLocationSave < SaveInterval)
        {
            return;
        }

        ctx.Session.LastLocationSave = DateTime.UtcNow;
        await characters.SaveLocationAsync(characterId, location.X, location.Y, location.Z);
    }
}
