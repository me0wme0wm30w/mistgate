using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Guilds;
using Mistgate.Game.GuildWars;
using Mistgate.Game.World;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.World.GuildWarPlunder;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.GuildWars;

/// <summary>
/// CLIENT_WORLD_REQ_PLUNDER_INFO: darksteel taken by all attackers (total) and by the requester's own guild, with two
/// attacking guilds on one running plunder.
/// </summary>
public sealed class PlunderInfoTests : IAsyncLifetime
{
    private const int PlunderId = 3010;

    private TestServer _server = null!;

    private long _defender;

    private long _firstAttacker;

    private long _secondAttacker;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _defender = await AddGuildAsync("Defender");
        _firstAttacker = await AddGuildAsync("First");
        _secondAttacker = await AddGuildAsync("Second");
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private async Task<long> AddGuildAsync(string name)
    {
        var master = await _server.CreateCharacterAsync();

        return await _server.WithDbAsync(async db =>
        {
            var guild = new Guild { Name = name, MasterId = master };
            db.Set<Guild>().Add(guild);
            await db.SaveChangesAsync();
            db.Set<GuildMember>().Add(new GuildMember { CharacterId = master, GuildId = guild.Id });
            await db.SaveChangesAsync();

            return guild.Id;
        });
    }

    private Task<long> MasterOfAsync(long guildId)
    {
        return _server.WithDbAsync(db => db.Set<Guild>()
            .Where(guild => guild.Id == guildId)
            .Select(guild => guild.MasterId)
            .SingleAsync());
    }

    private void OpenPlunder()
    {
        var battle = new GuildWarBattle
        {
            Id = 1,
            Kind = GuildWarKind.Plunder,
            SiteId = PlunderId,
            Round = 1,
            StageId = PlunderId,
            Zone = new Zone(88_002, PlunderId),
            Phase = GuildWarPhase.Battle,
        };
        battle.Guilds[_defender] = GuildWarRules.CampDefense;
        battle.AddScore(_firstAttacker, 100);
        battle.AddScore(_secondAttacker, 50);

        _server.Get<GuildWarRegistry>().Add(battle);
    }

    private static async Task<WORLD_CLIENT_ACK_PLUNDER_INFO> AskAsync(TestClient client)
    {
        await client.SendAsync<ReqPlunderInfoHandler>(new CLIENT_WORLD_REQ_PLUNDER_INFO { PlunderTid = PlunderId });

        return Assert.Single(client.Received<WORLD_CLIENT_ACK_PLUNDER_INFO>(PacketType.WorldClientAckPlunderInfo));
    }

    [GameDataFact]
    public async Task An_attacker_sees_the_total_and_its_own_guilds_share()
    {
        OpenPlunder();
        var client = _server.Connect(await MasterOfAsync(_firstAttacker));

        var reply = await AskAsync(client);

        Assert.Equal(150, reply.BlackIronPlunderTotalCount);
        Assert.Equal(100, reply.BlackIronPlunderCount);
    }

    [GameDataFact]
    public async Task The_defender_sees_the_total_and_no_share_of_its_own()
    {
        OpenPlunder();
        var client = _server.Connect(await MasterOfAsync(_defender));

        var reply = await AskAsync(client);

        Assert.Equal(150, reply.BlackIronPlunderTotalCount);
        Assert.Equal(0, reply.BlackIronPlunderCount);
    }

    [GameDataFact]
    public async Task A_player_without_a_guild_sees_only_the_total()
    {
        OpenPlunder();
        var client = _server.Connect(await _server.CreateCharacterAsync());

        var reply = await AskAsync(client);

        Assert.Equal(150, reply.BlackIronPlunderTotalCount);
        Assert.Equal(0, reply.BlackIronPlunderCount);
    }

    [GameDataFact]
    public async Task Without_a_running_plunder_the_channel_is_closed_and_nothing_was_taken()
    {
        var client = _server.Connect(await MasterOfAsync(_firstAttacker));

        var reply = await AskAsync(client);

        Assert.Equal(0u, reply.ChannelState);
        Assert.Equal(0, reply.BlackIronPlunderTotalCount);
    }
}
