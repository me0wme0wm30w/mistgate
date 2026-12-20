using Microsoft.Extensions.DependencyInjection;
using Mistgate.Domain.Characters;
using Mistgate.Game.Buffs;
using Mistgate.Game.Characters;
using Mistgate.Game.Party;
using Mistgate.Game.Stats;
using Mistgate.Game.Warp;
using Mistgate.Game.World;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Game.Combat;

/// <summary>
/// Bringing a player back to life with full HP / mana: GAME_CLIENT_REVIVAL_RESULT to it, GAME_CLIENT_BROADCAST_REVIVAL
/// to it and everyone around, then its full bars (GAME_CLIENT_CHANGE_INFO) at the maxima its stats give (gear and buffs
/// included), and the SYSTEM_DATA.RebirthAttachBuff short invincibility. Type 0 revives in place; any other
/// type (safe revival) also warps to the stage's safe spot. Used by CLIENT_GAME_REVIVAL and by the contests that revive
/// their fighters themselves (an Arena round start).
/// </summary>
public sealed class PlayerRevivalService(
    WorldService world,
    CharacterService characters,
    CharacterStatsService stats,
    WarpService warps,
    VitalsService vitals,
    BuffRegistry buffs,
    VitalsRegenRegistry regen,
    GameTables data)
{
    public const int ReviveInPlace = 0;

    /// <summary>Revive the character of <paramref name="ctx"/>. False when it has no character.</summary>
    public async Task<bool> ReviveAsync(PacketContext ctx, int type)
    {
        if (ctx.Session.CharacterId is not { } characterId
            || await characters.FindAsync(characterId) is not { } character)
        {
            return false;
        }

        // refills HP and mana to the stat maxima (live player and mana pool included) and saves them
        if (await stats.RefreshAsync(characterId, fillVitals: true) is not { } full)
        {
            return false;
        }

        var result = new _packet_game_client_revival_result { RevivedType = type, RevivedUid = characterId };
        await ctx.SendAsync(PacketType.GameClientRevivalResult, result);

        var revived = BuildRevival(characterId, character, full);
        await ctx.SendAsync(PacketType.GameClientBroadcastRevival, revived);

        if (world.Find(characterId) is { } player)
        {
            await world.BroadcastAsync(player, PacketType.GameClientBroadcastRevival, revived);

            // the revival alone leaves the bars on what they showed at death
            await regen.PushAsync(player);
            await ctx.Services.GetRequiredService<PartyMemberNotifyRegistry>().AliveAsync(player, alive: true);
        }

        // SYSTEM_DATA.RebirthAttachBuff: a short invincibility after reviving
        if (data.Table("SYSTEM_DATA").Rows.FirstOrDefault()?.Int("RebirthAttachBuff") is > 0 and var rebirthBuff)
        {
            await buffs.AttachAsync(BuffRegistry.Player(characterId), rebirthBuff, roll: false);
        }

        if (type != ReviveInPlace)
        {
            await warps.WarpAsync(ctx, warps.Escape(character.Location.StageId, character.ClassId));
        }

        return true;
    }

    private _packet_s_revival BuildRevival(long characterId, Character character, CharacterStats full) =>
        new()
        {
            Uid = (ulong)characterId,
            EntityType = WorldService.EntityTypeUser,
            Hp = (uint)full.MaxHp,
            Mana = (uint)full.MaxMana,
            Vigor = (uint)character.Vitals.Vigor,
            Rage = (uint)character.Vitals.Rage,
            MaxHp = (uint)full.MaxHp,
            MaxMana = (uint)full.MaxMana,
            MaxVigor = (uint)(full.MaxVigor > 0 ? full.MaxVigor : vitals.MaxVigor),
        };
}
