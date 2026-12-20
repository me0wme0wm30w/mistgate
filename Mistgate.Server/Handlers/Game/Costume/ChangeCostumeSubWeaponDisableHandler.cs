using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Costume;

/// <summary>
/// CLIENT_GAME_CHANGE_COSTUME_SUB_WEAPON_DISABLE {disable}: hide / show the sub weapon ->
/// GAME_CLIENT_CHANGE_COSTUME_SUB_WEAPON_DISABLE.
/// </summary>
[Packet(PacketType.ClientGameChangeCostumeSubWeaponDisable)]
public sealed class ChangeCostumeSubWeaponDisableHandler(GrowthService growth)
    : PacketHandler<CLIENT_GAME_CHANGE_COSTUME_SUB_WEAPON_DISABLE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHANGE_COSTUME_SUB_WEAPON_DISABLE req)
    {
        long characterId = ctx.Session.CharacterId ?? 0;
        var subWeapon = await growth.GetAsync(characterId, GrowthKind.CostumeSubWeapon, 0);
        subWeapon.Level = req.Disable ? 1 : 0;
        await growth.SaveAsync();

        var reply = new GAME_CLIENT_CHANGE_COSTUME_SUB_WEAPON_DISABLE
        {
            Disable = req.Disable,
            TagetCharacterUid = (ulong)characterId,
        };

        await ctx.SendAsync(PacketType.GameClientChangeCostumeSubWeaponDisable, reply);
    }
}
