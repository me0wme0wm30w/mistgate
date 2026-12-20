using Mistgate.Domain.Items;
using Mistgate.Game.Achievements;
using Mistgate.Game.Characters;
using Mistgate.Game.DeadValley;
using Mistgate.Game.GuildWars.Battlefields;
using Mistgate.Game.Guilds.Coop;
using Mistgate.Game.Instances;
using Mistgate.Game.PlayerKill;
using Mistgate.Game.Quests;
using Mistgate.Game.Stats;
using Mistgate.Game.World;
using Mistgate.Game.WorldServers;
using Mistgate.Net.Handling;
using Mistgate.Protocol;
using CharacterRecord = Mistgate.Domain.Characters.Character;
using WorldZone = Mistgate.Game.World.Zone;

namespace Mistgate.Server.Handlers.Game.Enter;

/// <summary>
/// CLIENT_GAME_END_LOADING (stage loaded) -> GAME_CLIENT_END_LOADING + GAME_CLIENT_WARP_END, then the player enters its
/// zone: it receives everyone already there and they receive it.
/// </summary>
[Packet(PacketType.ClientGameEndLoading)]
public sealed class EndLoadingHandler(
    CharacterService characters,
    WorldService world,
    CharacterStatsService stats,
    InstanceRegistry instances,
    InstanceTimerService instanceFlow,
    QuestService quests,
    WorldRegistry worlds,
    FieldIdentityService fieldIdentity)
    : PacketHandler<_packet_c_endLoading>
{
    // Item indices are 9 digits; the leading digit is the item family and weapons are family 2.
    private const int ItemFamilyDivisor = 100_000_000;
    private const int WeaponFamily = 2;

    public override async Task HandleAsync(PacketContext ctx, _packet_c_endLoading req)
    {
        await ctx.SendAsync(PacketType.GameClientEndLoading, new _packet_s_endLoading { Result = 0 });

        await ctx.SendAsync(PacketType.GameClientWarpEnd, new _packet_game_client_warp_end
        {
            WarpUserUid = (ulong)(ctx.Session.CharacterId ?? 0),
            UserTime = req.UserTime,
        });

        if (ctx.Session.CharacterId is not { } characterId
            || await characters.LoadFullAsync(characterId) is not { } character)
        {
            return;
        }

        // a player changing zones keeps its live HP / mana / rage, newer than the stored ones
        ctx.Services.GetRequiredService<LiveVitalsRegistry>().CopyTo(character);

        var player = await CreatePlayerAsync(ctx, character);

        // private instance (dungeon/party/raid) when the character was assigned one for this stage,
        // else the shared stage zone
        var zone = instances.ZoneForEnter(character.Id, character.Location.StageId, player.PlayWorldId);
        await world.EnterAsync(player, zone);
        await instanceFlow.OnEnteredAsync(ctx, player, zone);

        await RunEnterHooksAsync(ctx, player, zone, character.Id, character.Location.StageId);
    }

    private async Task<PlayerEntity> CreatePlayerAsync(PacketContext ctx, CharacterRecord character)
    {
        var weapon = character.Items.FirstOrDefault(IsEquippedWeapon);
        var maxHp = (await stats.ComputeAsync(character)).MaxHp;

        // the visited world on an expedition / Domination server
        var playWorld = worlds.PlayWorldOf(character.Id, character.WorldId);

        var player = new PlayerEntity
        {
            Session = ctx.Session,
            CharacterId = character.Id,
            ZoneUid = worlds.ZoneUid(playWorld, character.Location.StageId),
            Name = character.Name,
            ClassId = character.ClassId,
            Level = character.Level,
            WorldId = character.WorldId,
            PlayWorldId = playWorld,
            WeaponItemIndex = weapon?.ItemIndex ?? 0,
            CostumeId = character.CostumeId,
            HairColorIndex = character.HairColorIndex,
            ClothesColorIndex = character.ClothesColorIndex,
            Customization = character.Customization,
            Hp = character.Vitals.Hp,
            MaxHp = maxHp,
            CombatPoint = character.CombatPoint,
            Position = new _vector3 { X = character.Location.X, Y = character.Location.Y, Z = character.Location.Z },
        };

        await fieldIdentity.LoadAsync(player);

        // name colour, aggressor mark and bounty shown to others
        await ctx.Services.GetRequiredService<PkStateService>().PrepareAsync(player);

        return player;
    }

    /// <summary>What the arrival in <paramref name="zone"/> starts besides the zone itself.</summary>
    private async Task RunEnterHooksAsync(PacketContext ctx, PlayerEntity player, WorldZone zone, long characterId, int stageId)
    {
        // battlefields, war clock, altars
        var guildWarEntry = ctx.Services.GetRequiredService<GuildWarEntryService>();
        await guildWarEntry.OnEnteredAsync(ctx, player, zone);

        // a Dead Valley entrant joins the battle of its valley zone
        await ctx.Services.GetRequiredService<DeadValleyEntryService>().OnEnteredAsync(player, zone);

        // the PK mode in force here (a battlefield or a stage without PvP forces one)
        await ctx.Services.GetRequiredService<PkStateService>().OnEnteredAsync(player, zone);

        // quest Warp / MoveTo rows satisfied at the arrival point
        await quests.OnStageEnteredAsync(ctx, characterId);

        // guild cooperative missions that count entering this stage
        var coopMissions = ctx.Services.GetRequiredService<GuildCoopProgressService>();
        await coopMissions.OnStageEnteredAsync(characterId, stageId);

        // stage entry play-data counters (a stage other than the last one entered)
        await ctx.Services.GetRequiredService<PlayDataService>().StageEnteredAsync(ctx, characterId, stageId);
    }

    private static bool IsEquippedWeapon(InventoryItem item) =>
        item.IsEquipped && item.ItemIndex / ItemFamilyDivisor == WeaponFamily;
}
