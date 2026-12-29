using Mistgate.Game.Items;
using Mistgate.Protocol;
using Mistgate.Server.Handlers.Game.Item;
using Mistgate.Server.Handlers.Game.User;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Social;

/// <summary>
/// Character requests the server turns down are answered with notice codes the player sees as a message: a rename to a
/// name in use or an empty one, a quick slot outside the bar, an empty appearance change and a lock on an item the bag
/// does not hold.
/// </summary>
public sealed class CharacterRefusalTests : IAsyncLifetime
{
    private TestServer _server = null!;
    private TestClient _client = null!;

    public async Task InitializeAsync()
    {
        _server = await TestServer.StartAsync();
        _client = _server.Connect(await _server.CreateCharacterAsync());
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    [GameDataFact]
    public async Task Renaming_to_a_name_in_use_answers_name_in_use_and_keeps_the_name()
    {
        var other = await _server.CharacterAsync(await _server.CreateCharacterAsync());
        var before = (await _server.CharacterAsync(_client.CharacterId)).Name;

        var result = await RenameAsync(other.Name);

        Assert.Equal((int)PacketError.LoginExitsNick, result);
        ErrorClasses.AssertNotice(result);
        Assert.Equal(before, (await _server.CharacterAsync(_client.CharacterId)).Name);
    }

    [GameDataFact]
    public async Task Renaming_to_an_empty_name_answers_the_name_length_rule()
    {
        var result = await RenameAsync("   ");

        Assert.Equal((int)PacketError.CharacterCustomTitleChangeTooLongString, result);
        ErrorClasses.AssertNotice(result);
    }

    [GameDataFact]
    public async Task A_quick_slot_outside_the_bar_answers_wrong_quick_slot()
    {
        var request = new CLIENT_GAME_QUICKSLOT_UPDATE { SlotIndex = QuickslotUpdateHandler.MaxSlots, ItemIndex = 1 };
        await _client.SendAsync<QuickslotUpdateHandler>(request);

        var reply = Assert.Single(_client.Received<GAME_CLIENT_QUICKSLOT_UPDATE_RESULT>(
            PacketType.GameClientQuickslotUpdateResult));
        Assert.Equal((int)PacketError.UserWrongQuickSlotIndex, reply.Result);
        ErrorClasses.AssertNotice(reply.Result);
    }

    [GameDataFact]
    public async Task An_empty_appearance_change_answers_invalid_customization()
    {
        await _client.SendAsync<CustomizeChangeHandler>(new CLIENT_GAME_CUSTOMIZE_CHANGE());

        var reply = Assert.Single(_client.Received<GAME_CLIENT_CUSTOMIZE_CHANGE>(PacketType.GameClientCustomizeChange));
        Assert.Equal((int)PacketError.UserCustomizeElementVlaue, reply.Result);
        ErrorClasses.AssertNotice(reply.Result);
    }

    [GameDataFact]
    public async Task Locking_an_item_the_bag_does_not_hold_answers_item_not_found()
    {
        await _client.SendAsync<ChangeItemLockHandler>(new CLIENT_GAME_CHANGE_ITEM_LOCK { ItemUid = 987654321, IsLock = true });

        var reply = Assert.Single(_client.Received<GAME_CLIENT_CHANGE_ITEM_LOCK>(PacketType.GameClientChangeItemLock));
        Assert.Equal(ItemOpsService.ErrNotFound, reply.Result);
        ErrorClasses.AssertNotice(reply.Result);
    }

    private async Task<int> RenameAsync(string name)
    {
        _client.ClearSent();
        await _client.SendAsync<NameChangeHandler>(new CLIENT_GAME_NAME_CHANGE { NewName = name });

        return Assert.Single(_client.Received<GAME_CLIENT_NAME_CHANGE>(PacketType.GameClientNameChange)).Result;
    }
}
