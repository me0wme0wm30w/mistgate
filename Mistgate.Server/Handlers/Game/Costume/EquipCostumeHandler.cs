using Mistgate.Game.Costumes;
using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Costume;

/// <summary>
/// CLIENT_GAME_EQUIP_COSTUME {equip_costume_id}: wear a costume (legacy id, the client does not wait for a reply).
/// </summary>
[Packet(PacketType.ClientGameEquipCostume)]
public sealed class EquipCostumeHandler(CostumeService costumes) : PacketHandler<CLIENT_GAME_EQUIP_COSTUME>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_EQUIP_COSTUME req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var (result, _, _) = await costumes.EquipAsync(characterId, (int)req.EquipCostumeId);
        if (result == ItemOpsService.Ok)
        {
            await costumes.SaveAsync();
        }
    }
}
