using Mistgate.Game.Costumes;
using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Costume;

/// <summary>
/// CLIENT_GAME_EQUIP_COSTUME_NEW {equip_costume_id}: wear a costume on its COSTUME.CostumePartsType ->
/// GAME_CLIENT_EQUIP_COSTUME_NEW.
/// </summary>
[Packet(PacketType.ClientGameEquipCostumeNew)]
public sealed class EquipCostumeNewHandler(CostumeService costumes) : PacketHandler<CLIENT_GAME_EQUIP_COSTUME>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_EQUIP_COSTUME req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var (result, parts, previous) = await costumes.EquipAsync(characterId, (int)req.EquipCostumeId);
        if (result == ItemOpsService.Ok)
        {
            await costumes.SaveAsync();
        }

        await ctx.SendAsync(PacketType.GameClientEquipCostumeNew, new GAME_CLIENT_EQUIP_COSTUME
        {
            Result = (uint)result,
            Parts = (uint)parts,
            EquipCostumeId = req.EquipCostumeId,
            UnEquipCostumeId = (uint)previous,
        });
    }
}
