using Mistgate.Domain.Items;
using Mistgate.Game.Chatting;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Chatting;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Chatting;

/// <summary>
/// A world chat line, or an item shared on the world channel, uses up one chat ticket: the ticket's new stack reaches the
/// bag (CHANGE_ITEM_STACK, count 0 when it was the last one).
/// </summary>
public sealed class WorldChatTicketTests : IAsyncLifetime
{
    private const int FieldStage = 101003010;
    private const int Ticket = 1301202706;

    private TestServer _server = null!;
    private TestClient _client = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _client = _server.Connect(await _server.CreateCharacterAsync(level: 10));
        await _client.EnterWorldAsync(FieldStage, 0, 0, level: 10);
        _client.ClearSent();
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private async Task<InventoryItem> GiveAsync(int itemIndex, int count)
    {
        var item = new InventoryItem { CharacterId = _client.CharacterId, ItemIndex = itemIndex, StackCount = count };
        await _server.WithDbAsync(db =>
        {
            db.Items.Add(item);

            return db.SaveChangesAsync();
        });

        return item;
    }

    private _stack_item_info SentStack() =>
        _client.Received<_packet_s_change_item_stack>(PacketType.GameClientChangeItemStack).Single().ItemInfo;

    [GameDataFact]
    public async Task A_world_chat_line_sends_the_ticket_left()
    {
        var ticket = await GiveAsync(Ticket, 3);

        await _client.SendAsync<WorldChatmsgHandler>(new CLIENT_GAME_WORLD_CHATMSG
        {
            Msg = "hello",
            ChattingItemUid = (ulong)ticket.Id,
        });

        var stack = SentStack();
        Assert.Equal(((ulong)ticket.Id, 2), (stack.Itemuid, stack.Itemcount));
    }

    [GameDataFact]
    public async Task Sharing_an_item_on_the_world_channel_sends_the_last_ticket_as_used_up()
    {
        var ticket = await GiveAsync(Ticket, 1);
        var shared = await GiveAsync(Ticket, 5);

        await _client.SendAsync<ItemInfoShareHandler>(new CLIENT_GAME_ITEM_INFO_SHARE
        {
            ShareItemUid = (ulong)shared.Id,
            ChattingType = ChatChannel.World,
            ChattingItemUid = (ulong)ticket.Id,
        });

        var stack = SentStack();
        Assert.Equal(((ulong)ticket.Id, 0), (stack.Itemuid, stack.Itemcount));
    }
}
