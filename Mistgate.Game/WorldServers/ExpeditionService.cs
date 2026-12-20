using Microsoft.EntityFrameworkCore;
using Mistgate.Config;
using Mistgate.Domain.Characters;
using Mistgate.Game.Guilds;
using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.WorldServers;

/// <summary>
/// Expedition (server visit: another world of the region during the daily window). Starting one checks the conditions and
/// pays the cost (<see cref="ServerChangeRulesService"/>), then replies with the target gateway; the client reconnects there
/// and arrives at the visit arrival point (<see cref="ServerTravelService"/> takes it from there).
/// </summary>
public sealed class ExpeditionService(
    GameDbContext db,
    ServerConfig config,
    WorldRegistry worlds,
    ExpeditionRulesRegistry expedition,
    ServerChangeRulesService rules,
    GuildRankService guildRanks,
    TravelDepartureService departure)
{
    public async Task<GAME_CLIENT_SERVER_EXPEDITION_INFO> ExpeditionInfoAsync(Character character)
    {
        var window = expedition.Window;
        var visit = worlds.VisitOf(character.Id);
        var onExpedition = visit is { Kind: TransServerType.Expedition };

        return new GAME_CLIENT_SERVER_EXPEDITION_INFO
        {
            DestWorldId = onExpedition ? (uint)visit!.TargetWorldId : 0,
            DepartureTime = visit?.StartedAt ?? 0,
            GuildRank = (uint)await guildRanks.GuildRankOfAsync(character.Id),
            LifeCount = onExpedition ? visit!.LifeCount : expedition.LivesFor(character.ClassId),
            ExpeditionStartTime = window.Start,
            ExpeditionEndTime = window.End,
            AssassinModeUsedItem = visit?.AssassinMode ?? false,
        };
    }

    public async Task<GAME_CLIENT_SERVER_EXPEDITION_WORLD_LIST> ExpeditionWorldListAsync(Character character)
    {
        var open = expedition.Window.Contains(UnixTime.Now);

        var charactersPerWorld = await db.Characters
            .Where(owned => owned.AccountId == character.AccountId && owned.DeletedAt == null)
            .GroupBy(owned => owned.WorldId)
            .Select(world => new { world.Key, Count = world.Count() })
            .ToDictionaryAsync(world => world.Key, world => world.Count);

        var reply = new GAME_CLIENT_SERVER_EXPEDITION_WORLD_LIST
        {
            CurrentWorldId = (uint)worlds.PlayWorldOf(character.Id, character.WorldId),
        };

        var listed = worlds.All.Where(world =>
            world.Id == character.WorldId
            || !config.ExpeditionAnyWorldOfRegion
            || worlds.SameRegion(character.WorldId, world.Id));

        foreach (var world in listed)
        {
            reply.ExpeditionList.Add(new _ServerExpeditionInfo
            {
                WorldId = (uint)world.Id,
                WorldName = world.Name,
                ExpeditionStart = open && world.Open,
                ExpeditionDestination = expedition.IsDestination(character.WorldId, world.Id),
                CharacterCount = charactersPerWorld.GetValueOrDefault(world.Id),
                Users = worlds.VisitorCount(world.Id, TransServerType.Expedition),
                MaxUsers = expedition.MaxUsers,
                PlunderPossible = false,
            });
        }

        return reply;
    }

    /// <summary>Checks, cost, departure. Returns the reply and the consumed items.</summary>
    public async Task<(GAME_CLIENT_SERVER_EXPEDITION_START Reply, ItemChanges Changes)> StartExpeditionAsync(
        PacketContext ctx,
        int targetWorldId,
        bool assassin)
    {
        var reply = new GAME_CLIENT_SERVER_EXPEDITION_START { TargetWorldId = targetWorldId };
        var changes = new ItemChanges();

        var character = ctx.Session.CharacterId is { } characterId
            ? await db.Characters.FirstOrDefaultAsync(row => row.Id == characterId && row.DeletedAt == null)
            : null;

        if (character is null)
        {
            reply.Result = (int)PacketError.ServerExpeditionDataNullptr;
            return (reply, changes);
        }

        var window = expedition.Window;

        reply.Result = StartError(character, targetWorldId, window, UnixTime.Now);
        if (reply.Result == 0)
        {
            reply.Result = await rules.CheckAsync(character, ServerChangeFlow.Expedition, assassin, window);
        }

        if (reply.Result == 0)
        {
            reply.Result = await rules.ChargeAsync(character, ServerChangeFlow.Expedition, changes);
        }

        if (reply.Result != 0)
        {
            return (reply, changes);
        }

        var arrival = departure.Arrival(expedition.ArrivalWarpLocationId, expedition.ArrivalStageId);
        if (arrival is null)
        {
            reply.Result = (int)PacketError.ServerExpeditionTableValueError;
            return (reply, changes);
        }

        var lives = expedition.LivesFor(character.ClassId);
        await departure.DepartAsync(character, TransServerType.Expedition, targetWorldId, arrival, window.End, lives, assassin);

        reply.Ip = worlds.HostOf(targetWorldId);
        reply.Port = worlds.PortOf(targetWorldId);

        return (reply, changes);
    }

    /// <summary>Visit, target world, region, window and capacity checks before the table conditions (0 = ok).</summary>
    private int StartError(Character character, int targetWorldId, TravelWindow window, long now)
    {
        if (worlds.VisitOf(character.Id) is not null)
        {
            return (int)PacketError.ServerExpeditionAlreadyMove;
        }

        if (targetWorldId == character.WorldId)
        {
            return (int)PacketError.ServerExpeditionSelectServer;
        }

        if (worlds.Find(targetWorldId) is null)
        {
            return (int)PacketError.ServerExpeditionNotExistTargetWorldInfo;
        }

        if (config.ExpeditionAnyWorldOfRegion && !worlds.SameRegion(character.WorldId, targetWorldId))
        {
            return (int)PacketError.ServerExpeditionDifferentServerGroup;
        }

        if (!expedition.IsDestination(character.WorldId, targetWorldId))
        {
            return (int)PacketError.ServerExpeditionCannotDestinationServer;
        }

        if (!window.Contains(now))
        {
            return (int)PacketError.ServerExpeditionCannotUseTime;
        }

        if (worlds.VisitorCount(targetWorldId, TransServerType.Expedition) >= expedition.MaxUsers)
        {
            return (int)PacketError.ServerExpeditionOverMaxUsers;
        }

        return 0;
    }
}
