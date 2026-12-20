using Mistgate.Game.Arena;
using Mistgate.Game.Characters;
using Mistgate.Game.CompetitiveRaids;
using Mistgate.Game.Instances;
using Mistgate.Game.Party;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Party;

/// <summary>
/// CLIENT_GAME_PARTY_INSTANCE_DUNGEON_ENTER {world_boss_raid_id = INSTANCE_DUNGEON_INFO.DungeonId}: leader only; every
/// online party member that meets the requirements enters the same private instance (<see
/// cref="InstanceService.EnterAsync"/>). Failures: PARTY error to the leader +
/// WORLD_CLIENT_INSTANCE_DUNGEON_ENTER_ERROR. The id of an Arena field (BATTLE_FIELD_INFO.BattleFieldId) starts the
/// party's Arena match (<see cref="ArenaEntryService"/>), that of a Competitive Raid (COMPETE_DUNGEON_INFO.DungeonId) its
/// raid (<see cref="CompeteRaidEntryService"/>).
/// </summary>
[Packet(PacketType.ClientGamePartyInstanceDungeonEnter)]
public sealed class PartyInstanceDungeonEnterHandler(
    PartyService party,
    PresenceService presence,
    InstanceService instances,
    ArenaRulesRegistry arenaFields,
    CompeteRaidRulesRegistry competeRaids) : PacketHandler<CLIENT_GAME_PARTY_INSTANCE_DUNGEON_ENTER>
{
    /// <summary>Party error codes share this leading group number (code / 1,000,000).</summary>
    private const int PartyErrorGroup = 17;
    private const int ErrorGroupDivisor = 1000000;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_PARTY_INSTANCE_DUNGEON_ENTER req)
    {
        if (presence.Me(ctx) is not { } me) return;
        if (await party.MineAsync(me, leaderOnly: true) is not { } myParty) return;

        var error = await EnterAsync(ctx, (int)req.WorldBossRaidId);
        ctx.Log.LogInformation(
            "party {Uid}: instance dungeon {Dungeon} requested by {Name} -> {Result}",
            myParty.Uid,
            req.WorldBossRaidId,
            me.Name,
            error);

        if (error == 0) return;

        await party.ErrorAsync(me, ToPartyError(error));

        var enterError = new WORLD_CLIENT_INSTANCE_DUNGEON_ENTER_ERROR
        {
            ReceiveUserId = (ulong)me.CharacterId,
            ErrorId = error,
        };
        await ctx.SendAsync(PacketType.WorldClientInstanceDungeonEnterError, enterError);
    }

    private Task<int> EnterAsync(PacketContext ctx, int dungeonId)
    {
        if (arenaFields.IsField(dungeonId))
        {
            return ctx.Services.GetRequiredService<ArenaEntryService>().StartAsync(ctx, dungeonId);
        }

        if (competeRaids.IsRaid(dungeonId))
        {
            return ctx.Services.GetRequiredService<CompeteRaidEntryService>().StartAsync(ctx, dungeonId);
        }

        return instances.EnterAsync(ctx, dungeonId, withParty: true);
    }

    private static PacketError ToPartyError(int error)
    {
        var isPartyError = Enum.IsDefined(typeof(PacketError), error) && error / ErrorGroupDivisor == PartyErrorGroup;

        return isPartyError ? (PacketError)error : PacketError.PartyFailDungeonEnter;
    }
}
