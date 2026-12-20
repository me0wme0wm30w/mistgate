using Mistgate.Game.Costumes;
using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Costume;

/// <summary>CLIENT_GAME_UNEQUIP_COSTUME {un_equip_costume_id} -> GAME_CLIENT_UNEQUIP_COSTUME.</summary>
[Packet(PacketType.ClientGameUnequipCostume)]
public sealed class UnequipCostumeHandler(CostumeService costumes) : PacketHandler<CLIENT_GAME_UNEQUIP_COSTUME>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_UNEQUIP_COSTUME req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var (result, parts) = await costumes.UnequipAsync(characterId, (int)req.UnEquipCostumeId);
        if (result == ItemOpsService.Ok)
        {
            await costumes.SaveAsync();
        }

        await ctx.SendAsync(PacketType.GameClientUnequipCostume, new GAME_CLIENT_UNEQUIP_COSTUME
        {
            Result = (uint)result,
            Parts = (uint)parts,
            UnEquipCostumeId = req.UnEquipCostumeId,
        });
    }
}
