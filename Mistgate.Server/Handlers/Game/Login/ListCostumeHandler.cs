using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Costumes;
using Mistgate.Domain.Growth;
using Mistgate.Game.Characters;
using Mistgate.Game.Growth;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Login;

/// <summary>
/// CLIENT_GAME_COSTUME_LIST -> owned costumes (CharacterCostume; the creation costume counts as owned), equipped costume
/// per body part (CharacterSlotBinding Costume, defaulting to the character's costume) and hidden parts.
/// </summary>
[Packet(PacketType.ClientGameListCostume)]
public sealed class ListCostumeHandler(
    GameDbContext db,
    GrowthService growth,
    CharacterService characters,
    GameTables data) : PacketHandler<CLIENT_GAME_COSTUME_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_COSTUME_LIST req)
    {
        var reply = new GAME_CLIENT_COSTUME_LIST();

        if (ctx.Session.CharacterId is { } characterId && await characters.FindAsync(characterId) is { } character)
        {
            var owned = await db.Set<CharacterCostume>()
                .AsNoTracking()
                .Where(costume => costume.CharacterId == characterId)
                .ToListAsync();
            reply.CostumeList.AddRange(owned.Select(OwnedView));

            var creationCostumeId = character.CostumeId;
            if (creationCostumeId > 0 && owned.All(costume => costume.CostumeId != creationCostumeId))
            {
                reply.CostumeList.Add(new _costume_info { CostumeId = creationCostumeId });
            }

            var equipped = await growth.BindingsAsync(characterId, BindingKind.Costume);
            reply.EquipCostumeList.AddRange(equipped.Select(binding => EquippedView(binding, owned)));

            if (equipped.Count == 0 && creationCostumeId > 0)
            {
                reply.EquipCostumeList.Add(CreationCostumeView(creationCostumeId));
            }

            var hidden = await growth.BindingsAsync(characterId, BindingKind.CostumeHide);
            reply.CostumeHideList.AddRange(hidden.Select(binding => new _costume_hide_info
            {
                Parts = (uint)binding.Slot,
                IsHide = binding.Value != 0,
            }));
        }

        await ctx.SendAsync(PacketType.GameClientListCostume, reply);
    }

    private static _costume_info OwnedView(CharacterCostume costume) => new()
    {
        CostumeId = costume.CostumeId,
        PaletteGroupId = costume.PaletteGroupId,
        PaletteMainId = costume.PaletteMainId,
        PaletteMainBrightness = costume.PaletteMainBrightness,
        PaletteSubId = costume.PaletteSubId,
        PaletteSubBrightness = costume.PaletteSubBrightness,
    };

    private static _equip_costume_info EquippedView(CharacterSlotBinding binding, List<CharacterCostume> owned)
    {
        var costume = owned.FirstOrDefault(candidate => candidate.CostumeId == binding.Value);

        return new _equip_costume_info
        {
            Parts = (uint)binding.Slot,
            CostumeIndex = (int)binding.Value,
            PaletteGroupId = costume?.PaletteGroupId ?? 0,
            PaletteMainId = costume?.PaletteMainId ?? 0,
            PaletteMainBrightness = costume?.PaletteMainBrightness ?? 0,
            PaletteSubId = costume?.PaletteSubId ?? 0,
            PaletteSubBrightness = costume?.PaletteSubBrightness ?? 0,
        };
    }

    private _equip_costume_info CreationCostumeView(int costumeId)
    {
        var parts = data.Table("COSTUME").Find("CostumeId", costumeId)?.Int("CostumePartsType") ?? 1;

        return new _equip_costume_info { Parts = (uint)Math.Max(1, parts), CostumeIndex = costumeId };
    }
}
