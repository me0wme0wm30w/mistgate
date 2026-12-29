using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Characters;
using Mistgate.Domain.Guilds;
using Mistgate.Game.Guilds;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.World.GuildMember;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Guilds;

/// <summary>
/// The member lists of the other members follow a join (WORLD_CLIENT_GUILD_MEMBER_ADD with the newcomer) and a leave
/// (WORLD_CLIENT_GUILD_MEMBER_DEL), each with the new member count.
/// </summary>
public sealed class GuildMemberListSyncTests : IAsyncLifetime
{
    private const int FieldStage = 101003010;

    private TestServer _server = null!;
    private TestClient _master = null!;
    private TestClient _newcomer = null!;
    private long _guildId;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        var (masterId, guildId) = await GuildFixtures.MemberAsync(_server);
        _guildId = guildId;
        _master = _server.Connect(masterId);
        _newcomer = _server.Connect(await _server.CreateCharacterAsync(level: 60));
        await _master.EnterWorldAsync(FieldStage, 0, 0, level: 60);
        await _newcomer.EnterWorldAsync(FieldStage, 5000, 0, level: 60);
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private async Task JoinAsync()
    {
        await _newcomer.RunAsync<GuildLifecycleService>(async (lifecycle, _) =>
        {
            var (guild, character) = await _server.WithDbAsync(async db => (
                await db.Set<Guild>().AsNoTracking().FirstAsync(row => row.Id == _guildId),
                await db.Set<Character>().AsNoTracking().FirstAsync(row => row.Id == _newcomer.CharacterId)));

            Assert.Equal(PacketError.None, await lifecycle.JoinAsync(guild, character));
        });
    }

    [GameDataFact]
    public async Task The_members_see_a_newcomer_join()
    {
        _master.ClearSent();

        await JoinAsync();

        var added = Assert.Single(_master.Received<WORLD_CLIENT_GUILD_MEMBER_ADD>(PacketType.WorldClientGuildMemberAdd));
        Assert.Equal(((ulong)_newcomer.CharacterId, 2u), (added.Member.MemberUid, added.MemberCount));
        Assert.Empty(_newcomer.Received<WORLD_CLIENT_GUILD_MEMBER_ADD>(PacketType.WorldClientGuildMemberAdd));
    }

    [GameDataFact]
    public async Task The_members_see_a_member_leave()
    {
        await JoinAsync();
        _master.ClearSent();

        await _newcomer.SendAsync<GuildMemberLeaveHandler>(new CLIENT_WORLD_GUILD_MEMBER_LEAVE());

        var removed = Assert.Single(_master.Received<WORLD_CLIENT_GUILD_MEMBER_DEL>(PacketType.WorldClientGuildMemberDel));
        Assert.Equal(((ulong)_newcomer.CharacterId, 1u, true), (removed.DelUid, removed.MemberCount, removed.IsLeave));
    }
}
