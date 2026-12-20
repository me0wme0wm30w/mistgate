using Mistgate.Domain.Growth;
using Mistgate.Game.Growth;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Login;

/// <summary>
/// CLIENT_GAME_LUXURY_COSTUME_LIST -> equipped luxury costume items per part and hidden parts (CharacterSlotBinding).
/// </summary>
[Packet(PacketType.ClientGameLuxuryCostumeList)]
public sealed class LuxuryCostumeListHandler(GrowthService growth) : PacketHandler<CLIENT_GAME_LUXURY_COSTUME_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_LUXURY_COSTUME_LIST req)
    {
        var reply = new GAME_CLIENT_LUXURY_COSTUME_LIST();

        if (ctx.Session.CharacterId is { } characterId)
        {
            var equipped = await growth.BindingsAsync(characterId, BindingKind.LuxuryCostume);
            reply.EquipList.AddRange(equipped.Select(binding => new _equip_luxury_costume_info
            {
                Parts = (uint)binding.Slot,
                EquipItemUid = (ulong)binding.Value,
            }));

            var hidden = await growth.BindingsAsync(characterId, BindingKind.LuxuryHide);
            reply.HideList.AddRange(hidden.Select(binding => new _luxury_costume_hide_info
            {
                Parts = (uint)binding.Slot,
                IsHide = binding.Value != 0,
            }));
        }

        await ctx.SendAsync(PacketType.GameClientLuxuryCostumeList, reply);
    }
}
