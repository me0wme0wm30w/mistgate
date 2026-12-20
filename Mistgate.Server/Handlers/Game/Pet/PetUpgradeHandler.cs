using Mistgate.Game.Items;
using Mistgate.Game.Pets;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Pet;

/// <summary>
/// CLIENT_GAME_PET_UPGRADE {pet_tid}: grade up -> GAME_CLIENT_PET_UPGRADE {pte_grade, upgrade_result 1 success / 0
/// fail}.
/// </summary>
[Packet(PacketType.ClientGamePetUpgrade)]
public sealed class PetUpgradeHandler(PetService pets, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_PET_UPGRADE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_PET_UPGRADE req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var changes = new ItemChanges();

        var (result, upgraded) = await pets.UpgradeAsync(characterId, req.PetTid, changes);
        if (result == ItemOpsService.Ok)
        {
            await pets.SaveAsync();
        }

        var reply = new GAME_CLIENT_PET_UPGRADE
        {
            Result = result,
            PetTid = req.PetTid,
            PteGrade = await pets.GradeAsync(characterId, req.PetTid),
            UpgradeResult = upgraded ? 1 : 0,
        };
        reply.DelItem.AddRange(changes.Stacks);
        reply.Costinfo.AddRange(changes.Costs);
        await ctx.SendAsync(PacketType.GameClientPetUpgrade, reply);

        await stats.PushAsync(ctx, ctx.Session.CharacterId ?? 0);
    }
}
