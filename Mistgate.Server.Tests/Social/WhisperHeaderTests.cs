using Mistgate.Domain.Chatting;
using Mistgate.Domain.Characters;
using Mistgate.Domain.Guilds;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Chatting.Chatting;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Social;

/// <summary>Whisper headers of offline characters carry their guild name and profile.</summary>
public sealed class WhisperHeaderTests : IAsyncLifetime
{
    private TestServer _server = null!;

    public async Task InitializeAsync() => _server = await TestServer.StartAsync();

    public async Task DisposeAsync() => await _server.DisposeAsync();

    [GameDataFact]
    public async Task The_whisper_history_shows_the_offline_senders_guild_name_and_profile()
    {
        var me = _server.Connect(await _server.CreateCharacterAsync());
        var sender = await _server.CreateCharacterAsync();
        await _server.WithDbAsync(async db =>
        {
            var guild = new Guild { Name = "Wolves" };
            db.Set<Guild>().Add(guild);
            db.Set<CharacterProfile>().Add(new CharacterProfile { CharacterId = sender, Profile = "hello" });
            db.Set<WhisperMessage>().Add(new WhisperMessage { SenderId = sender, ReceiverId = me.CharacterId, Message = "hi" });
            await db.SaveChangesAsync();

            db.Set<GuildMember>().Add(new GuildMember { CharacterId = sender, GuildId = guild.Id });
            await db.SaveChangesAsync();
        });

        await me.SendAsync<WhisperChattingListHandler>(
            new CLIENT_CHATTING_WHISPER_CHATTING_LIST { TargetUserUid = (ulong)sender });

        var list = Assert.Single(
            me.Received<CHATTING_CLIENT_WHISPER_CHATTING_LIST>(PacketType.ChattingClientWhisperChattingList));
        var header = Assert.Single(list.ChatmsgInfo).ChatHeader;
        Assert.Equal(("Wolves", "hello"), (header.GuildName, header.Profile));
        Assert.Equal("hello", list.TargetUserProfile);
    }
}
