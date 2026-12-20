using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Content;
using Mistgate.Domain.Progress;
using Mistgate.Game.Buffs;
using Mistgate.Game.Instances;
using Mistgate.Game.Party;
using Mistgate.Game.World;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Domination;
using Mistgate.Server.Handlers.Game.Enter;
using Mistgate.Server.Handlers.Game.Party;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Contests;

/// <summary>
/// Players for the contest tests (Arena, Competitive Raid): characters that log into a field, a contest party formed
/// the way the game forms it (created with its stage type, members joining, the second team moving over with the
/// team change request), and arrivals in the contest's instance through the real end-of-loading request.
/// </summary>
public static class ContestPlayers
{
    public const int FieldStage = 101003010;

    /// <summary>The Power Score the contest players have once their party is formed (above every contest's minimum).</summary>
    public const int StrongPower = 150_000;

    private const int MaxPowerAttempts = 20;

    /// <summary>The Arena and Competitive Raid entry tickets (DUNGEON_TICKET).</summary>
    public static readonly long[] ContestTickets = [10, 11];

    /// <summary>
    /// A character of <paramref name="level"/>, in the field. Its contest tickets exist before it arrives, so the daily
    /// reset that runs in the background on arrival only refreshes them.
    /// </summary>
    public static async Task<TestClient> LogInAsync(TestServer server, int level, int classId = 1)
    {
        var characterId = await server.CreateCharacterAsync(classId, level);
        await server.WithDbAsync(db => db.Characters
            .Where(character => character.Id == characterId)
            .ExecuteUpdateAsync(set => set.SetProperty(character => character.Location.StageId, FieldStage)));

        var client = server.Connect(characterId);
        await client.RunAsync<DungeonService>(async (dungeons, _) =>
        {
            foreach (var ticketType in ContestTickets)
            {
                await dungeons.TicketAsync(characterId, ticketType);
            }

            await dungeons.SaveAsync();
        });

        await client.SendAsync<EndLoadingHandler>(new _packet_c_endLoading());

        return client;
    }

    /// <summary>
    /// A party of <paramref name="stageType"/> led by the first of <paramref name="teamOne"/>; the members of
    /// <paramref name="teamTwo"/> join and move to the other team themselves. Every member then has
    /// <see cref="StrongPower"/> (the stored Power Score is recomputed as characters come and go).
    /// </summary>
    public static async Task<PartyGroup> FormAsync(
        TestServer server,
        uint stageType,
        IReadOnlyList<TestClient> teamOne,
        IReadOnlyList<TestClient> teamTwo)
    {
        var attribute = new _party_attribute { PartyStageType = stageType };
        await teamOne[0].SendAsync<CreatePartyRequestHandler>(new _packet_c_create_party_request
        {
            CreatePartyAttribute = attribute,
        });

        var party = server.Get<PartyRegistry>().Of(teamOne[0].CharacterId)!;
        foreach (var member in teamOne.Skip(1))
        {
            await JoinAsync(server, party, member, secondTeam: false);
        }

        foreach (var member in teamTwo)
        {
            await JoinAsync(server, party, member, secondTeam: true);
        }

        await SetPowerAsync(server, teamOne.Concat(teamTwo), StrongPower);

        return party;
    }

    /// <summary><paramref name="member"/> joins the party, then moves to the second team when asked to.</summary>
    public static async Task JoinAsync(TestServer server, PartyGroup party, TestClient member, bool secondTeam)
    {
        await member.RunAsync<PartyService>(async (parties, _) =>
        {
            var player = server.Get<WorldService>().Find(member.CharacterId)!;
            Assert.True(await parties.Registry.JoinAsync(party, await parties.MemberForAsync(player)));
        });

        if (secondTeam)
        {
            await member.SendAsync<ChangeBattleTeamHandler>(new CLIENT_SERVER_CHANGE_BATTLE_TEAM());
        }
    }

    /// <summary>
    /// Gives the characters a stored Power Score. A background stat refresh (buffs gained on arrival or on joining)
    /// recomputes it from their stats, so it is set again until it holds through a buff tick.
    /// </summary>
    public static async Task SetPowerAsync(TestServer server, IEnumerable<TestClient> clients, int combatPoint)
    {
        var ids = clients.Select(client => client.CharacterId).ToList();
        var settleTime = TimeSpan.FromMilliseconds(BuffRegistry.TickMs * 2);

        for (var attempt = 0; attempt < MaxPowerAttempts; attempt++)
        {
            ids.ForEach(server.Get<BuffStateRegistry>().ClearStatsDirty);
            await server.WithDbAsync(db => db.Characters
                .Where(character => ids.Contains(character.Id))
                .ExecuteUpdateAsync(set => set.SetProperty(character => character.CombatPoint, combatPoint)));

            await Task.Delay(settleTime);

            var held = await server.WithDbAsync(db => db.Characters
                .Where(character => ids.Contains(character.Id))
                .AllAsync(character => character.CombatPoint == combatPoint));
            if (held)
            {
                return;
            }
        }
    }

    /// <summary>The leader starts the contest with its id (BattleFieldId / DungeonId).</summary>
    public static Task StartAsync(TestClient leader, int contestId) =>
        leader.SendAsync<PartyInstanceDungeonEnterHandler>(new CLIENT_GAME_PARTY_INSTANCE_DUNGEON_ENTER
        {
            WorldBossRaidId = (uint)contestId,
        });

    /// <summary>The error the start answered (0 = none).</summary>
    public static int StartError(TestClient leader) =>
        leader.Received<WORLD_CLIENT_INSTANCE_DUNGEON_ENTER_ERROR>(PacketType.WorldClientInstanceDungeonEnterError)
            .Select(error => error.ErrorId)
            .LastOrDefault();

    /// <summary>The client finished loading the stage it was warped to.</summary>
    public static Task ArriveAsync(TestClient client) => client.SendAsync<EndLoadingHandler>(new _packet_c_endLoading());

    public static Task<long> CounterAsync(TestServer server, long characterId, int playDataId)
    {
        return server.WithDbAsync(db => db.Set<CharacterPlayData>()
            .Where(playData => playData.CharacterId == characterId && playData.PlayDataId == playDataId)
            .Select(playData => playData.Count)
            .SingleOrDefaultAsync());
    }

    /// <summary>The character's DUNGEON_TICKET count of a type (as stored; null = never used).</summary>
    public static Task<long?> TicketsAsync(TestServer server, long characterId, long ticketType)
    {
        return server.WithDbAsync(db => db.Set<ContentProgress>()
            .Where(row => row.CharacterId == characterId && row.Kind == ContentKinds.DungeonTicket && row.Key == ticketType)
            .Select(row => (long?)row.Value)
            .SingleOrDefaultAsync());
    }
}
