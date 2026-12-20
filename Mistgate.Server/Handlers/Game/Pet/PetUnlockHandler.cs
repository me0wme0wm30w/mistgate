using Mistgate.Game.Items;
using Mistgate.Game.Pets;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Pet;

/// <summary>
/// CLIENT_GAME_PET_UNLOCK {open_pet_tid}: consume PET.UnlockNeedItem* -> GAME_CLIENT_PET_UNLOCK {pet_info}.
/// </summary>
[Packet(PacketType.ClientGamePetUnlock)]
public sealed class PetUnlockHandler(PetService pets, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_PET_UNLOCK>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_PET_UNLOCK req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var changes = new ItemChanges();

        int result = await pets.UnlockAsync(characterId, req.OpenPetTid, changes);
        if (result == ItemOpsService.Ok)
        {
            await pets.SaveAsync();
        }

        var reply = new GAME_CLIENT_PET_UNLOCK
        {
            Result = result,
            PetInfo = await pets.ViewAsync(characterId, req.OpenPetTid),
        };
        reply.DelItemList.AddRange(changes.Stacks);
        await ctx.SendAsync(PacketType.GameClientPetUnlock, reply);

        await stats.PushAsync(ctx, ctx.Session.CharacterId ?? 0);
    }
}
