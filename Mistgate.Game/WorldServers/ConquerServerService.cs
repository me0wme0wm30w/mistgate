using Microsoft.EntityFrameworkCore;
using Mistgate.Config;
using Mistgate.Domain.Characters;
using Mistgate.Domain.Content;
using Mistgate.Game.Characters;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.WorldServers;

/// <summary>
/// Domination (conquer) server: cross-server world, one entry per round. CLIENT_GAME_CONQUER_SERVER_START -> round, entries,
/// conditions (<see cref="ServerChangeRulesService"/>) -> reply with the target Gateway ip/port; the client reconnects there and
/// arrives at SYSTEM_DATA_CONQUER_SERVER Conquer_Server_Arrival_Warp_locationID (<see cref="ServerTravelService"/> takes it from there).
/// </summary>
public sealed class ConquerServerService(GameDbContext db, ServerConfig config, WorldRegistry worlds, ConquerRulesRegistry conquer,
    ServerChangeRulesService rules, GuildRankService guildRanks, ContentProgressService progress, TravelDepartureService departure)
{
    public Task<int> RoundUsesAsync(long characterId, TravelWindow round)
    {
        return db.Set<ContentProgress>()
            .Where(entry => entry.CharacterId == characterId && entry.Kind == ContentKinds.ConquerRound && entry.Key == round.Start)
            .Select(entry => (int)entry.Value)
            .FirstOrDefaultAsync();
    }

    public async Task<GAME_CLIENT_CONQUER_SERVER_INFO> ConquerInfoAsync(Character character)
    {
        var now = UnixTime.Now;
        var rounds = TravelSchedule.ConquerRounds(config, now);
        var currentRound = TravelSchedule.CurrentRound(config, now);

        var latestUse = await db.Set<ContentProgress>()
            .Where(entry => entry.CharacterId == character.Id && entry.Kind == ContentKinds.ConquerRound)
            .OrderByDescending(entry => entry.Time)
            .Select(entry => entry.Time)
            .FirstOrDefaultAsync();

        var info = new GAME_CLIENT_CONQUER_SERVER_INFO
        {
            LatestUseTime = latestUse,
            GuildRank = (uint)await guildRanks.GuildRankOfAsync(character.Id),
            LifeCount = 0,
            RoundUseCount = currentRound is { } round ? await RoundUsesAsync(character.Id, round) : 0,
            UserCount = conquer.OnlineCount,
            WorldBossState = 0,
        };
        info.RoundInfo.AddRange(rounds.Select(window => new _conquer_server_round_info
        {
            RoundId = window.Id,
            StartTime = window.Start,
            EndTime = window.End,
        }));

        return info;
    }

    /// <summary>CLIENT_GAME_CONQUER_SERVER_START: round, entries, conditions; departure to the Domination server.</summary>
    public async Task<GAME_CLIENT_CONQUER_SERVER_START> StartConquerAsync(PacketContext ctx)
    {
        var response = new GAME_CLIENT_CONQUER_SERVER_START { ConquerServerWorldId = config.ConquerWorldId };

        var character = ctx.Session.CharacterId is { } characterId
            ? await db.Characters.FirstOrDefaultAsync(row => row.Id == characterId && row.DeletedAt == null)
            : null;
        if (character is null)
        {
            response.Result = (int)PacketError.ConquerServerDataNullptr;
            return response;
        }

        var round = TravelSchedule.CurrentRound(config, UnixTime.Now);
        var roundUses = round is { } current ? await RoundUsesAsync(character.Id, current) : 0;

        response.Result = EntryError(character.Id, round);
        if (response.Result == 0)
        {
            response.Result = await rules.CheckAsync(character, ServerChangeFlow.Conquer, window: round, roundUses: roundUses);
        }

        if (response.Result != 0)
        {
            return response;
        }

        var arrival = departure.Arrival(
            (int)conquer.Param("Conquer_Server_Arrival_Warp_locationID"),
            (int)conquer.Param("Conquer_Server_Arrival_Stage"));
        if (arrival is null)
        {
            response.Result = (int)PacketError.ConquerServerTableValueError;
            return response;
        }

        var roundProgress = await progress.GetAsync(character.Id, ContentKinds.ConquerRound, round!.Value.Start);
        roundProgress.Value += 1;
        roundProgress.Time = UnixTime.Now;
        ContentProgressService.Touch(roundProgress);

        await departure.DepartAsync(character, TransServerType.Conquer, config.ConquerWorldId, arrival, round.Value.End, 0, false);

        response.Ip = worlds.HostOf(config.ConquerWorldId);
        response.Port = worlds.PortOf(config.ConquerWorldId);

        return response;
    }

    /// <summary>Checks that do not need the rules table: already travelling, no round running, or the server is full.</summary>
    private int EntryError(long characterId, TravelWindow? round)
    {
        var visit = worlds.VisitOf(characterId);
        if (visit is { Kind: TransServerType.Expedition })
        {
            return (int)PacketError.ConquerServerExpeditionAlreadyMove;
        }

        if (visit is not null)
        {
            return (int)PacketError.ConquerServerAlreadyMove;
        }

        if (round is null)
        {
            return (int)PacketError.ConquerServerNotExistRoundInProgress;
        }

        var population = conquer.OnlineCount + worlds.VisitorCount(config.ConquerWorldId, TransServerType.Conquer);
        if (population >= conquer.MaxUsers)
        {
            return (int)PacketError.ConquerServerUserIsFull;
        }

        return 0;
    }
}
