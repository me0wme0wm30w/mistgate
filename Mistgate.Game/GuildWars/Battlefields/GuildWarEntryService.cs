using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Mistgate.Domain.Characters;
using Mistgate.Domain.Guilds;
using Mistgate.Game.Characters;
using Mistgate.Game.GuildWars.Altars;
using Mistgate.Game.GuildWars.Sabuk;
using Mistgate.Game.GuildWars.Siege;
using Mistgate.Game.GuildWars.Tournament;
using Mistgate.Game.Guilds;
using Mistgate.Game.Runtime;
using Mistgate.Game.Warp;
using Mistgate.Game.World;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Game.GuildWars.Battlefields;

/// <summary>
/// Getting onto and off a war battlefield: CLIENT_GAME_ENTER_*_BATTLE_FIELD and plain warps onto a battlefield stage
/// (camp entry spot of the battle's instance zone; the escape position saved on the way in is where leaving returns),
/// arrival (END_LOADING: the war's *_ZONE_ENTER_INFO, stale arrivals sent home, field altars kept populated), kicks,
/// and war monster interaction.
/// </summary>
public sealed class GuildWarEntryService(
    GuildWarRegistry registry,
    GuildWarKindService kinds,
    GuildService guilds,
    CharacterService characters,
    WarpService warps,
    GuildAltarService altars,
    IServiceProvider services,
    ILogger<GuildWarEntryService> log)
{
    private GameTables Data => guilds.Data;

    /// <summary>0, or the refusal of every new battlefield entry while the server is stopping.</summary>
    private int DrainRefusal => services.GetRequiredService<ServerDrainRegistry>().EntryRefusal;

    /// <summary>
    /// Enter a war battlefield: the battle must be open (ready / battle), the character's guild must fight in it or the
    /// field must be open to all (the war may refuse, e.g. plunder ranking); then a warp to the camp's entry spot.
    /// Returns 0 or a PacketError.
    /// </summary>
    public async Task<int> EnterAsync(PacketContext ctx, GuildWarKind kind, int siteId = 0, int slot = 0)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return (int)PacketError.CommonNotExistsCharacter;
        }

        if (DrainRefusal is not 0 and var refusal)
        {
            return refusal;
        }

        var character = await characters.FindAsync(characterId);
        if (character is null)
        {
            return (int)PacketError.CommonNotExistsCharacter;
        }

        if (await guilds.MineAsync(characterId) is not (var guild, _))
        {
            return (int)GuildWarErrors.NotMember(kind);
        }

        var openBattles = registry.BattlesOf(kind, siteId)
            .Where(battle => battle.Instanced && battle.Phase is GuildWarPhase.Ready or GuildWarPhase.Battle)
            .ToList();

        if (openBattles.Count == 0)
        {
            return (int)GuildWarErrors.NotOpen(kind);
        }

        var target = PickBattle(openBattles, guild, slot);
        if (target is null)
        {
            return (int)GuildWarErrors.NotSelected(kind);
        }

        var joinError = await JoinAsync(target, guild);
        if (joinError != PacketError.None)
        {
            return (int)joinError;
        }

        return await WarpInAsync(ctx, character, guild, target, kind);
    }

    /// <summary>
    /// CLIENT_GAME_ENTER_OCCUPATION_BATTLE_FIELD: enter the castle siege of <paramref name="occupationId"/> (SiegeId,
    /// or the siege stage id) at status 5 / 6 and not in the battle's last 10 minutes (<see cref="SiegeEntryRules"/>).
    /// Returns 0 or a PacketError.
    /// </summary>
    public async Task<int> EnterSiegeAsync(PacketContext ctx, uint occupationId)
    {
        if (DrainRefusal is not 0 and var refusal)
        {
            return refusal;
        }

        var siege = SiegeEntryRules.Resolve(Data, occupationId);
        if (siege is null)
        {
            return (int)PacketError.SiegeFailByInvalidReqInStatus;
        }

        var siegeId = siege.Int("SiegeId");
        var error = SiegeEntryRules.Check(registry.Current(GuildWarKind.Siege, siegeId), UnixTime.Now);

        if (error != PacketError.None)
        {
            return (int)error;
        }

        return await EnterAsync(ctx, GuildWarKind.Siege, siegeId);
    }

    /// <summary>
    /// A warp request onto a battlefield stage (map / portal / waiting-zone warp onto e.g. WARP_LOCATION
    /// EnterWarpLocationId_*): enter the war that stage belongs to (stage type 21 siege, 22/23 sabuk field, 31 plunder,
    /// 40 tournament). A fallback only: the client enters through the CLIENT_GAME_ENTER_*_BATTLE_FIELD packets; the
    /// siege goes through the same rules (<see cref="EnterSiegeAsync"/>).
    /// </summary>
    public Task<int> EnterStageAsync(PacketContext ctx, int stageId)
    {
        var stageType = Data.Stages.TryGetValue(stageId, out var stage) ? stage.StageType : "";

        return stageType switch
        {
            "21" when SiegeEntryRules.Resolve(Data, (uint)stageId) is not null =>
                EnterSiegeAsync(ctx, (uint)stageId),
            "22" or "23" when Data.Table("GUILD_WAR_SABUK_ROUND").Find("StageId", stageId) is { } round =>
                EnterAsync(ctx, GuildWarKind.Sabuk, SabukService.SiteId, round.Int("SabukRoundId")),
            "31" when Data.Table("GUILD_WAR_PLUNDER").Find("StageId", stageId) is { } plunder =>
                EnterAsync(ctx, GuildWarKind.Plunder, plunder.Int("PlunderId")),
            "40" =>
                EnterAsync(ctx, GuildWarKind.Tournament, GuildTournamentService.SiteId),
            _ =>
                Task.FromResult((int)PacketError.WarpNotOpenTime),
        };
    }

    /// <summary>
    /// Send a character out of its battlefield, back where it came from (escape position / stage return point).
    /// </summary>
    public async Task<int> KickAsync(long characterId)
    {
        var battle = registry.BattleOf(characterId);
        registry.Release(characterId);

        var player = guilds.World.Find(characterId);
        if (player is null)
        {
            return (int)PacketError.CommonNotExistsCharacter;
        }

        var character = await characters.FindAsync(characterId);
        if (character is null)
        {
            return (int)PacketError.CommonNotExistsCharacter;
        }

        // Open-field wars have no instance to leave.
        if (battle is not null && !battle.Instanced)
        {
            return 0;
        }

        var home = warps.Return(character.Location.StageId, character.ClassId);

        return await warps.WarpAsync(ContextFor(player), home);
    }

    /// <summary>
    /// After END_LOADING (EndLoadingHandler): start the war and siege eve clocks, push the battlefield state to a player
    /// arriving on a battlefield, send stale arrivals (battle over / guild not in it) home, keep field altars / sanctums
    /// populated.
    /// </summary>
    public async Task OnEnteredAsync(PacketContext ctx, PlayerEntity player, Zone zone)
    {
        services.GetRequiredService<GuildWarClockRegistry>().Start();
        services.GetRequiredService<SiegeEveRegistry>().Start();

        var battle = registry.BattleIn(zone.Uid);
        if (battle is null)
        {
            await OnEnteredOutsideBattleAsync(player, zone);
            return;
        }

        var guildId = (await guilds.MemberAsync(player.CharacterId))?.GuildId ?? 0;

        if (battle.Instanced && (guildId == 0 || !battle.Guilds.ContainsKey(guildId)))
        {
            await KickAsync(player.CharacterId);
            return;
        }

        if (!battle.Instanced && guildId != 0)
        {
            battle.User(player.CharacterId, player.Name, guildId, player.ClassId);
        }

        registry.Assign(player.CharacterId, battle);

        await SendZoneEnterInfoAsync(battle, player);
    }

    public bool IsBattlefieldStage(int stageId)
    {
        return Data.Stages.TryGetValue(stageId, out var stage) && GuildWarRules.IsBattlefieldStageType(stage.StageType);
    }

    /// <summary>The war's *_ZONE_ENTER_INFO for a player on the battlefield.</summary>
    public async Task SendZoneEnterInfoAsync(GuildWarBattle battle, PlayerEntity player)
    {
        var guildId = battle.Users.TryGetValue(player.CharacterId, out var user)
            ? user.GuildId
            : (await guilds.MemberAsync(player.CharacterId))?.GuildId ?? 0;

        await kinds.For(battle.Kind).SendZoneEnterInfoAsync(battle, player, guildId);
    }

    /// <summary>
    /// GUILD_WAR_MONSTER_INTERACTION*: a player opened / used / closed a war monster's interaction. An own guild's
    /// sabuk outpost is a respawn point the player can warp to; anything else only logs (the client has no reply id for
    /// these requests).
    /// </summary>
    public async Task InteractAsync(PacketContext ctx, ulong objectUid, uint action, bool close = false)
    {
        var characterId = ctx.Session.CharacterId;
        var battle = characterId is { } id ? registry.BattleOf(id) : null;
        var objective = battle is { Fighting: true } ? battle.ObjectiveOf(objectUid) : null;

        if (characterId is null || battle is null || objective is null)
        {
            ctx.Log.LogInformation(
                "guild war: interaction {Request} with {Uid} ignored (no war monster)",
                ctx.Request,
                objectUid);
            return;
        }

        if (close || action == 0)
        {
            return;
        }

        var guildId = (await guilds.MemberAsync(characterId.Value))?.GuildId ?? 0;

        var isOwnOutpost = objective.Role == GuildWarObjectiveRole.Outpost
            && objective.OwnerGuildId == guildId
            && guildId != 0;

        if (!isOwnOutpost)
        {
            return;
        }

        var outpost = new WarpTarget(battle.StageId, objective.Spawn.X, objective.Spawn.Y, objective.Spawn.Z)
        {
            ZoneUid = battle.Zone.Uid,
        };

        var result = await warps.WarpAsync(ctx, outpost);

        ctx.Log.LogInformation(
            "guild war: outpost warp of {Char} in battle {Id} -> {Result}",
            characterId,
            battle.Id,
            result);
    }

    public PacketContext ContextFor(PlayerEntity player) => new(player.Session, default, services, log);

    private async Task<int> WarpInAsync(
        PacketContext ctx,
        Character character,
        Guild guild,
        GuildWarBattle target,
        GuildWarKind kind)
    {
        var camp = target.CampOf(guild.Id);
        var entrySpot = EntrySpot(target, camp);

        if (entrySpot is null)
        {
            return (int)PacketError.WarpWrongLocationId;
        }

        registry.Assign(character.Id, target);
        target.User(character.Id, character.Name, guild.Id, character.ClassId);

        var result = await warps.WarpAsync(ctx, entrySpot with { ZoneUid = target.Zone.Uid });
        if (result != 0)
        {
            registry.Release(character.Id);
        }

        log.LogInformation(
            "guild war: {Name} ({Guild}) enters battle {Id} {Kind} camp {Camp} -> {Result}",
            character.Name,
            guild.Name,
            target.Id,
            kind,
            camp,
            result);

        return result;
    }

    /// <summary>The battle the guild already fights in, else an open-entry battle of its world.</summary>
    private static GuildWarBattle? PickBattle(List<GuildWarBattle> openBattles, Guild guild, int slot)
    {
        bool InSlot(GuildWarBattle battle) => slot == 0 || battle.Slot == slot;

        var ownBattle = openBattles.FirstOrDefault(battle => battle.Guilds.ContainsKey(guild.Id) && InSlot(battle));
        if (ownBattle is not null)
        {
            return ownBattle;
        }

        return openBattles.FirstOrDefault(battle =>
            battle.OpenEntry
            && InSlot(battle)
            && (battle.WorldId == 0 || battle.WorldId == guild.WorldId));
    }

    private async Task OnEnteredOutsideBattleAsync(PlayerEntity player, Zone zone)
    {
        if (IsBattlefieldStage(zone.StageId))
        {
            log.LogInformation(
                "guild war: {Name} arrived on battlefield stage {Stage} without a battle -> back",
                player.Name,
                zone.StageId);

            await KickAsync(player.CharacterId);
            return;
        }

        // Leaving an open-field war's zone ends the character's part in it.
        var previous = registry.BattleOf(player.CharacterId);
        if (previous is { Instanced: false } && previous.Zone.Uid != zone.Uid)
        {
            registry.Release(player.CharacterId);
        }

        await altars.EnsureAsync(zone);
    }

    /// <summary>List a guild on an open battlefield (war rules first) and check the per-guild entrance cap.</summary>
    private async Task<PacketError> JoinAsync(GuildWarBattle battle, Guild guild)
    {
        var war = kinds.For(battle.Kind);

        if (!battle.Guilds.ContainsKey(guild.Id))
        {
            var error = await war.CanJoinAsync(battle, guild);
            if (error != PacketError.None)
            {
                return error;
            }

            battle.Guilds.TryAdd(guild.Id, war.JoinCamp);
        }

        var entranceCap = battle.Kind == GuildWarKind.Tournament
            ? Data.Table("GUILD_TOURNAMENT_INFO").Rows.FirstOrDefault()?.Int("MaxGuildEntranceCount") ?? 0
            : 0;

        if (entranceCap <= 0)
        {
            return PacketError.None;
        }

        var guildPlayersInZone = battle.Zone.Players.Values
            .Count(player => battle.Users.TryGetValue(player.CharacterId, out var user) && user.GuildId == guild.Id);

        return guildPlayersInZone >= entranceCap ? PacketError.GuildTournamentZoneUserFull : PacketError.None;
    }

    private WarpTarget? EntrySpot(GuildWarBattle battle, int camp)
    {
        return battle.Entries.GetValueOrDefault(camp)
            ?? battle.Entries.GetValueOrDefault(0)
            ?? battle.Entries.Values.FirstOrDefault()
            ?? warps.StartOf(battle.StageId);
    }
}
